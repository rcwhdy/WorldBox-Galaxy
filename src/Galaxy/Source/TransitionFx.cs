using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    /// <summary>
    /// Full-screen black overlay used for map/space cuts and planet switches.
    /// </summary>
    public class TransitionFx : MonoBehaviour
    {
        public static TransitionFx Instance;

        public static bool Busy { get { return Instance != null && Instance.gameObject.activeSelf; } }
        private CanvasGroup _group;
        private Image _image;
        private Text _status;
        private float _nextRefresh;

        private void Update()
        {
            if (_status == null) return;
            if (!PlanetSwitcher.Switching) { _status.text = ""; return; }
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.2f;
            bool catching = GalaxyRuntime.Mode == GalaxyMode.CatchingUp;
            string label = catching ? "Catching up" : "Loading planet";
            if (catching && MapBox.instance != null && MapBox.instance.map_stats != null)
                label += "   " + System.Math.Max(0, (GalaxyRuntime.Save.galaxyClock -
                    MapBox.instance.map_stats.world_time) / 60.0).ToString("0.0") + " yr left";
            _status.text = label + new string('.', 1 + ((int)(Time.unscaledTime * 3) % 3));
        }

        public static TransitionFx Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("GalaxyTransition");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Instance = go.AddComponent<TransitionFx>();
            Instance.Build();
            return Instance;
        }

        private void Build()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            gameObject.AddComponent<GraphicRaycaster>();

            GameObject imageGo = new GameObject("Black", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            RectTransform rt = imageGo.GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _image = imageGo.GetComponent<Image>();
            _image.color = Color.black;
            _image.raycastTarget = true;
            GameObject status = new GameObject("Status", typeof(RectTransform), typeof(Text));
            _status = status.GetComponent<Text>();
            _status.rectTransform.SetParent(rt, false);
            _status.rectTransform.sizeDelta = new Vector2(900, 80);
            try { _status.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { _status.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            _status.alignment = TextAnchor.MiddleCenter;
            _status.fontSize = 26;
            _status.color = new Color(0.74f, 0.89f, 1f);
            _group = imageGo.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        public void SetBlack()
        {
            EnsureActive();
            StopAllCoroutines();
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
        }

        public void FadeOut(float duration, Action onBlack)
        {
            EnsureActive();
            StopAllCoroutines();
            StartCoroutine(FadeRoutine(1f, duration, onBlack));
        }

        public void FadeIn(float duration)
        {
            EnsureActive();
            StopAllCoroutines();
            StartCoroutine(FadeRoutine(0f, duration, null));
        }

        private void EnsureActive()
        {
            if (_group == null) Build();
            gameObject.SetActive(true);
        }

        private IEnumerator FadeRoutine(float target, float duration, Action onBlack)
        {
            _group.blocksRaycasts = true;
            float start = _group.alpha;
            float time = 0f;
            if (duration <= 0.001f)
            {
                _group.alpha = target;
            }
            else
            {
                while (time < duration)
                {
                    time += Time.unscaledDeltaTime;
                    _group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(time / duration));
                    yield return null;
                }
                _group.alpha = target;
            }
            try { if (onBlack != null) onBlack(); }
            catch (Exception e)
            {
                GalaxyLog.Error("Transition failed: " + e);
                FadeIn(0.2f);
                if (GalaxyView.Active) GalaxyView.Instance.Hide();
            }
            if (target <= 0.001f)
            {
                _group.blocksRaycasts = false;
                gameObject.SetActive(false);
            }
        }
    }
}
