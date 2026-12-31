using System;
using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    public partial class GalaxyView
    {
        public static bool InFlight;
        private float _progress;
        private bool _ascending;
        private int _flightFrame;
        private PlanetView _home;
        private GameObject _blendCanvas;
        private RawImage _spaceLayer;
        private RenderTexture _spaceFrame;

        public void ReturnToMap()
        {
            if (!Active || PlanetSwitcher.Switching) return;
            if (InFlight) { _ascending = false; return; }
            try { BeginFlight(false); }
            catch (Exception e) { GalaxyLog.Error("Return fade: " + e); Hide(); }
        }

        private void BeginFlight(bool ascending)
        {
            _home = _planets.Find(p => p.data.id == GalaxyRuntime.LoadedPlanetId);
            if (_home == null || _camera == null) throw new InvalidOperationException("Missing camera or planet");
            _ascending = ascending;
            _progress = ascending ? 0f : 1f;
            _flightFrame = Time.frameCount;
            InFlight = true;

            _blendCanvas = new GameObject("Galaxy fade", typeof(RectTransform), typeof(Canvas));
            var canvas = _blendCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // The native map stays underneath the live space camera. The HUD
            // is one order higher so it can use the same blend weight.
            canvas.sortingOrder = 31000;
            _spaceLayer = new GameObject("Space layer", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _spaceLayer.raycastTarget = false;
            var rect = _spaceLayer.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
            _spaceLayer.enabled = false;
            if (!ascending) RestoreVanillaUi();
            BlendViews();
        }

        private void BlendViews()
        {
            float alpha = FlightCurve.Opacity(_progress);
            if (_capture == null)
            {
                int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
                if (_spaceFrame == null || _spaceFrame.width != width || _spaceFrame.height != height)
                {
                    ReleaseSpaceFrame();
                    _spaceFrame = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                    _camera.targetTexture = _spaceFrame;
                    _spaceLayer.texture = _spaceFrame;
                }
                _camera.enabled = true;
                _spaceLayer.color = new Color(1, 1, 1, alpha);
                _spaceLayer.enabled = alpha > 0;
            }
            GalaxyHUD.Instance.Fade(alpha, false);
        }

        private void ReleaseSpaceFrame()
        {
            if (_spaceFrame == null) return;
            if (_camera != null) _camera.targetTexture = null;
            if (_spaceLayer != null) _spaceLayer.texture = null;
            RenderTexture.ReleaseTemporary(_spaceFrame);
            _spaceFrame = null;
        }

        private void AdvanceFlight()
        {
            if (_flightFrame == Time.frameCount) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.001f && !GalaxyCompat.WorldfallActive())
                _ascending = wheel < 0;

            if (_capture != null && _ascending)
            {
                var map = _capture.Step();
                if (map != null)
                {
                    _home.surfaceMaterial.mainTexture = map;
                    if (_home.surfaceMaterial.HasProperty("_NormalMap"))
                        QueueSurface(_home.data, map, _home.surfaceMaterial, _capture.Pixels);
                    _capture = null;
                }
            }

            _progress = FlightCurve.Step(_progress, _ascending, Time.unscaledDeltaTime, _capture == null);
            BlendViews();
            if (_progress <= 0 && !_ascending) Hide();
            else if (_progress >= 1 && _ascending)
            {
                EndBlend();
                HideVanillaUi();
                GalaxyHUD.Instance.Fade(1, true);
            }
        }

        private void EndBlend()
        {
            if (!InFlight) return;
            InFlight = false;
            ReleaseSpaceFrame();
            if (_blendCanvas != null)
            {
                _blendCanvas.SetActive(false);
                Destroy(_blendCanvas);
            }
            _spaceLayer = null;
            _blendCanvas = null;
            _home = null;
        }
    }
}
