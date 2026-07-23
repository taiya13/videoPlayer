#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using VRC.Udon;
using VRC.SDK3.Video.Components;          // VRCUnityVideoPlayer
using VRC.SDK3.Video.Components.Base;     // BaseVRCVideoPlayer
using SmartVideoPlayer.Poc1;

namespace SmartVideoPlayer.Poc1.EditorTools
{
    /// <summary>
    /// [PoC専用・破棄] メニュー1クリックで PoC-1 検証シーンを組み立てる補助。
    ///
    /// 使い方: メニュー「SmartVideoPlayer/PoC1/Build Test Objects (current scene)」
    /// 生成後にやること:
    ///   1) Catalog の URL 3本を実在する短い動画URLに差し替える（例のままだと再生失敗する）
    ///   2) VideoPlayer の描画先(RenderTexture)・AudioSource は目視確認用に任意で調整
    /// ※ 本ビルダーは best-effort。SDKバージョン差で一部フィールド名が異なる場合は
    ///   Console の警告に従い手動で設定するか、README の手動手順を使うこと。
    /// </summary>
    public static class Poc1SceneBuilder
    {
        private const string ROOT = "PoC1_Root";

        [MenuItem("SmartVideoPlayer/PoC1/Build Test Objects (current scene)")]
        public static void Build()
        {
            if (GameObject.Find(ROOT) != null &&
                !EditorUtility.DisplayDialog("PoC1", ROOT + " already exists. Rebuild will create a duplicate. Continue?", "Continue", "Cancel"))
                return;

            var root = new GameObject(ROOT);

            // ---- Core (logic) ----
            var catalogGo = Child(root, "CatalogStore");
            var catalog = catalogGo.AddUdonSharpComponent<Poc1CatalogStore>();

            var metaGo = Child(root, "MetaSource");
            var meta = metaGo.AddUdonSharpComponent<Poc1MetaSource>();

            var ctlGo = Child(root, "Controller");
            var controller = ctlGo.AddUdonSharpComponent<Poc1Controller>();

            // ---- Playback (Backend + VideoPlayer on SAME GameObject) ----
            var vpGo = Child(root, "VideoPlayer");
            var unityVp = vpGo.AddComponent<VRCUnityVideoPlayer>();
            vpGo.AddComponent<AudioSource>();
            var backend = vpGo.AddUdonSharpComponent<Poc1VideoBackend>();

            // ---- UI ----
            var canvasGo = Child(root, "UI_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            var crt = canvasGo.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(800, 600);
            crt.localScale = Vector3.one * 0.003f;
            crt.localPosition = new Vector3(0, 1.4f, 2f);

            var loggerGo = Child(canvasGo, "StatusText");
            var statusText = loggerGo.AddComponent<TextMeshProUGUI>();
            statusText.fontSize = 18;
            statusText.text = "(log)";
            var lrt = loggerGo.GetComponent<RectTransform>();
            lrt.anchoredPosition = new Vector2(200, 0);
            lrt.sizeDelta = new Vector2(360, 560);
            var logger = loggerGo.AddUdonSharpComponent<Poc1Logger>();

            // 5 cards
            var cards = new Poc1Card[5];
            var cardUdons = new UdonBehaviour[5];
            for (int i = 0; i < 5; i++)
            {
                var cardGo = Child(canvasGo, "Card_" + i);
                var img = cardGo.AddComponent<Image>();
                img.color = new Color(0.2f, 0.2f, 0.25f, 1f);
                var btn = cardGo.AddComponent<Button>();
                btn.targetGraphic = img;
                var crt2 = cardGo.GetComponent<RectTransform>();
                crt2.sizeDelta = new Vector2(360, 70);
                crt2.anchoredPosition = new Vector2(-200, 220 - i * 90);

                var labelGo = Child(cardGo, "Label");
                var label = labelGo.AddComponent<TextMeshProUGUI>();
                label.fontSize = 20;
                label.alignment = TextAlignmentOptions.Center;
                label.text = "Card " + i;

                var card = cardGo.AddUdonSharpComponent<Poc1Card>();
                cards[i] = card;
                SetRef(card, "label", label);
                cardUdons[i] = UdonSharpEditorUtility.GetBackingUdonBehaviour(card);

                // Button.onClick -> Udon SendCustomEvent("OnCardPressed")
                try { UnityEventTools.AddStringPersistentListener(btn.onClick, cardUdons[i].SendCustomEvent, "OnCardPressed"); }
                catch { Debug.LogWarning("[PoC1 builder] Card_" + i + " onClick wiring failed. Wire manually: Button.OnClick -> UdonBehaviour.SendCustomEvent(\"OnCardPressed\")"); }
            }

            // control buttons (self-test / summary)
            MakeUdonButton(canvasGo, "Btn_SelfTest", "Resolve Self-Test", new Vector2(-200, -240),
                           UdonSharpEditorUtility.GetBackingUdonBehaviour(controller), "RunResolveSelfTest");
            MakeUdonButton(canvasGo, "Btn_Summary", "Print Summary", new Vector2(-200, -310),
                           UdonSharpEditorUtility.GetBackingUdonBehaviour(controller), "PrintSummary");

            // ---- wire data & references ----
            WireCatalog(catalog);
            WireBackend(backend, unityVp, controller);
            WireLogger(logger, statusText);
            WireController(controller, catalog, meta, backend, cards, logger);

            Selection.activeGameObject = root;
            Debug.Log("[PoC1 builder] Built. NEXT: set 3 real video URLs on CatalogStore.catalogUrls, then Build & Test.");
        }

        // ---------- wiring helpers ----------

        private static void WireCatalog(Poc1CatalogStore catalog)
        {
            var so = new SerializedObject(catalog);
            var urls = so.FindProperty("catalogUrls");
            var ids = so.FindProperty("catalogVideoIds");
            string[] idVals = { "VID_A", "VID_B", "VID_C" };
            // NOTE: 例URL。実在する短い動画URLに差し替えること（VID_X はカタログに入れない）
            string[] urlVals = {
                "https://example.com/REPLACE_ME_A.mp4",
                "https://example.com/REPLACE_ME_B.mp4",
                "https://example.com/REPLACE_ME_C.mp4"
            };
            if (urls != null)
            {
                urls.arraySize = 3;
                for (int i = 0; i < 3; i++)
                {
                    var el = urls.GetArrayElementAtIndex(i);
                    var urlStr = el.FindPropertyRelative("url");
                    if (urlStr != null) urlStr.stringValue = urlVals[i];
                    else Debug.LogWarning("[PoC1 builder] VRCUrl inner field 'url' not found; set catalogUrls manually in Inspector.");
                }
            }
            if (ids != null)
            {
                ids.arraySize = 3;
                for (int i = 0; i < 3; i++) ids.GetArrayElementAtIndex(i).stringValue = idVals[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(catalog);
        }

        private static void WireBackend(Poc1VideoBackend backend, BaseVRCVideoPlayer vp, Poc1Controller controller)
        {
            var so = new SerializedObject(backend);
            SetProp(so, "videoPlayer", vp);
            SetProp(so, "listener", controller);
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(backend);
        }

        private static void WireLogger(Poc1Logger logger, TextMeshProUGUI target)
        {
            var so = new SerializedObject(logger);
            SetProp(so, "target", target);
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(logger);
        }

        private static void WireController(Poc1Controller c, Poc1CatalogStore catalog, Poc1MetaSource meta,
                                           Poc1VideoBackend backend, Poc1Card[] cards, Poc1Logger logger)
        {
            var so = new SerializedObject(c);
            SetProp(so, "catalog", catalog);
            SetProp(so, "meta", meta);
            SetProp(so, "backend", backend);
            SetProp(so, "logger", logger);
            var cardsProp = so.FindProperty("cards");
            if (cardsProp != null)
            {
                cardsProp.arraySize = cards.Length;
                for (int i = 0; i < cards.Length; i++)
                    cardsProp.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(c);
        }

        // ---------- primitive helpers ----------

        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        private static void SetRef(UdonSharpBehaviour usb, string field, Object value)
        {
            var so = new SerializedObject(usb);
            SetProp(so, field, value);
            so.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(usb);
        }

        private static void SetProp(SerializedObject so, string field, Object value)
        {
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[PoC1 builder] field not found: " + field); return; }
            p.objectReferenceValue = value;
        }

        private static void MakeUdonButton(GameObject parent, string name, string text, Vector2 pos,
                                           UdonBehaviour target, string method)
        {
            var go = Child(parent, name);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.3f, 0.2f, 1f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360, 60);
            rt.anchoredPosition = pos;

            var labelGo = Child(go, "Label");
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.fontSize = 20; label.alignment = TextAlignmentOptions.Center; label.text = text;

            try { UnityEventTools.AddStringPersistentListener(btn.onClick, target.SendCustomEvent, method); }
            catch { Debug.LogWarning("[PoC1 builder] " + name + " onClick wiring failed. Wire manually -> SendCustomEvent(\"" + method + "\")"); }
        }
    }
}
#endif
