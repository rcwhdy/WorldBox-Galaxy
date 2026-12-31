using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView
    {
        private PlanetView _pressedPlanet, _lastPlanet;
        private Spacecraft _pressedCraft;
        private Vector2 _press, _lastPoint;
        private bool _tracking, _dragging;
        private float _lastClickTime;

        private void ClearPointer()
        {
            _tracking = _dragging = false;
            _pressedPlanet = _lastPlanet = null;
            _pressedCraft = null;
            _lastClickTime = -1f;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ClearPointer();
        }

        private bool Blocked(Vector2 point)
        {
            return (GalaxyHUD.Instance != null && GalaxyHUD.Instance.BlocksSpace(point)) ||
                GalaxyWorldHUD.BlocksPointer(point);
        }

        private bool EventSystemBlocked() { return Blocked(Input.mousePosition); }

        // Ray-sphere entry distance. Avoid the cancellation in b*b - dot(c,c)
        // at long range by projecting the closest point first.
        private static float Entry(Ray ray, Vector3 center, float radius)
        {
            Vector3 v = center - ray.origin;
            float d = Vector3.Dot(v,ray.direction);
            float h = radius*radius - (v - ray.direction*d).sqrMagnitude;
            if (h < 0 || d <= 0) return float.PositiveInfinity;
            return Mathf.Max(0,d-Mathf.Sqrt(h));
        }

        private PlanetView PickPlanet(Vector2 point)
        {
            Ray ray = _camera.ScreenPointToRay(point);
            float sun=float.PositiveInfinity;
            foreach(var star in _suns)if(star!=null)
                sun=Mathf.Min(sun,Entry(ray,star.transform.position,star.transform.lossyScale.x*.5f));
            float closest = sun;
            PlanetView hit = null, nearby = null;
            float tolerance = Mathf.Clamp(Screen.height*.012f,8,18);
            float best = tolerance;
            foreach (var pv in _planets)
            {
                Vector3 center = pv.go.transform.position;
                float distance = Entry(ray,center,pv.data.visualRadius);
                if (distance < closest)
                {
                    closest = distance;
                    hit = pv;
                }
                Vector3 screen = _camera.WorldToScreenPoint(center);
                if (screen.z <= 0 || BehindSun(center)) continue;
                float pixels = _camera.WorldToScreenPoint(center+_camera.transform.up*pv.data.visualRadius).y-screen.y;
                float delta = Vector2.Distance(point,(Vector2)screen);
                if (pixels < tolerance && delta < best)
                {
                    nearby = pv;
                    best = delta;
                }
            }
            if (hit != null) return hit;
            int tag = GalaxyHUD.Instance == null ? -1 : GalaxyHUD.Instance.TagAt(point);
            if (tag >= 0 && tag < _planets.Count) return _planets[tag];
            return float.IsInfinity(sun) ? nearby : null;
        }

        private void HandleSelection()
        {
            Pointer(Input.mousePosition,Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));
        }

        private void Pointer(Vector2 point, bool down, bool up)
        {
            float slop = Mathf.Clamp(Screen.height*.007f,6,14);
            if (down)
            {
                if (Blocked(point)) { ClearPointer(); return; }
                _press = point;
                _tracking = true;
                _dragging = false;
                _pressedCraft = PickCraft(point);
                _pressedPlanet = _pressedCraft == null ? PickPlanet(point) : null;
                // The camera may already be recentering after the first click.
                if (_pressedPlanet == null && _lastPlanet != null && _lastPlanet == _selected &&
                    Time.unscaledTime-_lastClickTime < .35f && (point-_lastPoint).sqrMagnitude < slop*slop &&
                    !BehindSun(_lastPlanet.go.transform.position))
                    _pressedPlanet = _lastPlanet;
            }
            if (!_tracking) return;
            if ((point-_press).sqrMagnitude > slop*slop) _dragging = true;
            if (!up) return;
            if (_dragging || Blocked(point)) { ClearPointer(); return; }
            _tracking = false;
            if (_pressedCraft != null)
            {
                Spacecraft craft = _pressedCraft;
                _pressedCraft = null;
                _pressedPlanet = null;
                SelectCraft(craft);
                _lastPoint = point;
                _lastClickTime = Time.unscaledTime;
                _lastPlanet = null;
                return;
            }
            var found = _pressedPlanet;
            _pressedPlanet = null;
            bool twice = found != null && found == _lastPlanet && found == _selected &&
                Time.unscaledTime-_lastClickTime < .35f;
            _lastPoint = point;
            _lastClickTime = Time.unscaledTime;
            if(found!=null)SetSystemFor(found.data.id);
            _lastPlanet = _selected = found;
            _selectedCraft = null;
            if (twice)
            {
                ClearPointer();
                PlanetSwitcher.Enter(found.data);
            }
        }
    }
}
