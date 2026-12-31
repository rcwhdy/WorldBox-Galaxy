using System;
using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    public partial class GalaxyView
    {
        public static bool InFlight;
        private Camera _mapCamera;
        private Vector3 _mapOrigin, _farPosition;
        private Quaternion _farRotation;
        private float _mapSize, _progress, _speed, _duration;
        private bool _ascending, _closeEntry;
        private int _flightFrame;
        private PlanetView _home;
        private RenderTexture _buffer;
        private GameObject _blendCanvas;
        private RawImage _spaceLayer;
        private Mesh _globe;
        private Vector3[] _vertices;
        private Vector2[] _originalUV, _flightUV;
        private MeshFilter _surface;
        private Mesh _standardGlobe;

        public void ReturnToMap()
        {
            if (!Active || PlanetSwitcher.Switching) return;
            if (InFlight) { _ascending = false; return; }
            try { BeginFlight(false); }
            catch (Exception e) { GalaxyLog.Error("Return flight: " + e); Hide(); }
        }

        private void BeginFlight(bool ascending, bool closeEntry = false)
        {
            _closeEntry = closeEntry;
            _home = _planets.Find(p => p.data.id == GalaxyRuntime.LoadedPlanetId);
            if (_home == null || MoveCamera.instance == null) throw new InvalidOperationException("Missing camera or planet");
            _mapCamera = MoveCamera.instance.main_camera;
            _mapSize = _mapCamera.orthographicSize;
            _mapOrigin = _mapCamera.transform.position;
            _farRotation = _camera.transform.localRotation;
            _farPosition = _camera.transform.localPosition;
            _ascending = ascending;
            _progress = ascending ? 0f : 1f;
            _speed = ascending ? 1f : -1f;
            _flightFrame = Time.frameCount;
            _duration = ascending ? 1.55f : 1.15f;
            if (_mapSize < MapBox.height * 0.35f) _duration += 0.55f;
            InFlight = true;

            _blendCanvas = new GameObject("Galaxy live dissolve", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = _blendCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            _spaceLayer = new GameObject("Space", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _spaceLayer.raycastTarget = false;
            RectTransform rect = _spaceLayer.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
            if (!ascending) RestoreVanillaUi();
            if (_home.hasSnapshot)
            {
                _surface = _home.go.GetComponent<MeshFilter>();
                _standardGlobe = _surface.sharedMesh;
                _globe = _surface.mesh;
                _vertices = _globe.vertices;
                _originalUV = _globe.uv;
                _flightUV = new Vector2[_vertices.Length];
            }
            RenderFlight();
        }

        private void AdvanceFlight()
        {
            if (_flightFrame == Time.frameCount) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.001f && !GalaxyCompat.WorldfallActive())
                _ascending = wheel < 0;
            _progress = FlightCurve.Step(_progress, ref _speed, _ascending, Time.unscaledDeltaTime, _duration);
            RenderFlight();
            if (_progress <= 0 && !_ascending)
            {
                Hide();
                return;
            }
            if (_progress >= 1 && _ascending)
            {
                EndBlend();
                HideVanillaUi();
                GalaxyHUD.Instance.Fade(1, true);
            }
        }

        private float ZoomLimit()
        {
            if (_closeEntry)
            {
                // Invert FlightCurve.Distance so the map blend never pulls
                // past the matched framing and then rebounds.
                float ratio = _distance / Mathf.Max(.001f, _home.data.visualRadius);
                float tan = Mathf.Tan(_camera.fieldOfView * .5f * Mathf.Deg2Rad);
                return .5f * Mathf.Max(1, MapBox.height) * tan * Mathf.Sqrt(Mathf.Max(0, ratio * ratio - 1));
            }
            float extent = Mathf.Max(MapBox.height, MapBox.width / Mathf.Max(0.1f, _mapCamera.aspect));
            return Mathf.Max(_mapSize * 1.12f, extent * 1.22f);
        }

        private void RenderFlight()
        {
            if (_buffer == null || _buffer.width != Screen.width || _buffer.height != Screen.height)
            {
                ReleaseBuffer();
                _buffer = RenderTexture.GetTemporary(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height), 24,
                    RenderTextureFormat.ARGB32);
                _camera.targetTexture = _buffer;
                _spaceLayer.texture = _buffer;
            }
            float t = _progress;
            float center = FlightCurve.Ease(0, 0.40f, t);
            float size = ZoomLimit();
            float zoom = FlightCurve.Zoom(_mapSize, size, t);
            Vector3 focus = new Vector3(MapBox.width * 0.5f, MapBox.height * 0.5f, _mapOrigin.z);
            _mapCamera.transform.position = Vector3.Lerp(_mapOrigin, focus, center);
            _mapCamera.orthographicSize = zoom;

            // Match the globe silhouette to the map's projected height.
            // sin(angular radius) = planet radius / distance to centre.
            float tan = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 planet = _home.go.transform.localPosition;
            float orbit = FlightCurve.Orbit(t);
            Vector3 offset = _farPosition - planet;
            float far = Mathf.Max(0.01f, offset.magnitude);
            Vector3 front = _farRotation * Vector3.back;
            Vector3 direction = Vector3.Slerp(front, offset / far, orbit);
            _camera.transform.localRotation = _farRotation;
            float distance = FlightCurve.Distance(zoom, Mathf.Max(1, MapBox.height),
                _home.data.visualRadius, tan, far, t);
            _camera.transform.localPosition = planet + direction * distance;
            if (_globe != null) ProjectSurface(zoom, tan, distance, orbit);

            // Off-centre worlds stay aligned while the map recentres.
            _camera.ResetProjectionMatrix();
            Vector3 point = _mapCamera.WorldToViewportPoint(new Vector3(focus.x, focus.y, 0));
            Matrix4x4 projection = _camera.projectionMatrix;
            projection.m02 += (1 - 2 * point.x) * (1 - FlightCurve.Ease(0.40f, 0.44f, t));
            projection.m12 += (1 - 2 * point.y) * (1 - FlightCurve.Ease(0.40f, 0.44f, t));
            _camera.projectionMatrix = projection;

            _spaceLayer.color = new Color(1, 1, 1, FlightCurve.Opacity(t));
            GalaxyHUD.Instance.Fade(FlightCurve.Ease(0.72f, 0.99f, t), false);
        }

        // During the dissolve a visible point on the sphere samples the tile
        // directly underneath it in the orthographic map, including off-axis views.
        private void ProjectSurface(float zoom, float tan, float distance, float orbit)
        {
            Quaternion rotation = Quaternion.Inverse(_farRotation) * _home.go.transform.localRotation;
            float diameter = _home.data.visualRadius * 2;
            float matchedZoom = FlightCurve.Zoom(_mapSize,
                ZoomLimit(), 0.44f);
            if (orbit > 0)
            {
                zoom = matchedZoom;
                distance = FlightCurve.Distance(zoom, MapBox.height, _home.data.visualRadius, tan, distance, 0);
            }
            float scale = zoom / tan;
            float unwrap = FlightCurve.Ease(0.25f, 0.88f, orbit);
            for (int i = 0; i < _vertices.Length; i++)
            {
                Vector3 v = rotation * _vertices[i] * diameter;
                float factor = scale / Mathf.Max(0.001f, distance + v.z);
                Vector2 projected = new Vector2(0.5f + v.x * factor / MapBox.width,
                    0.5f + v.y * factor / MapBox.height);
                projected.x = Mathf.Clamp01(projected.x);
                projected.y = Mathf.Clamp01(projected.y);
                _flightUV[i] = Vector2.Lerp(projected, _originalUV[i], unwrap);
            }
            _globe.uv = _flightUV;
        }

        private void ReleaseBuffer()
        {
            if (_buffer == null) return;
            if (_camera != null) _camera.targetTexture = null;
            if (_spaceLayer != null) _spaceLayer.texture = null;
            RenderTexture.ReleaseTemporary(_buffer);
            _buffer = null;
        }

        private void EndBlend()
        {
            if (!InFlight) return;
            InFlight = false;
            if (_globe != null)
            {
                if (_surface != null) _surface.sharedMesh = _standardGlobe;
                Destroy(_globe);
                _globe = null;
                _surface = null;
                _vertices = null;
                _originalUV = _flightUV = null;
            }
            ReleaseBuffer();
            if (_blendCanvas != null)
            {
                _blendCanvas.SetActive(false);
                Destroy(_blendCanvas);
            }
            if (_camera != null) _camera.ResetProjectionMatrix();
            if (_mapCamera != null)
            {
                _mapCamera.transform.position = _mapOrigin;
                _mapCamera.orthographicSize = _mapSize;
                if (MoveCamera.instance != null && MoveCamera.instance.main_camera == _mapCamera)
                    MoveCamera.instance.setTargetZoom(_mapSize);
            }
            _home = null;
        }
    }
}
