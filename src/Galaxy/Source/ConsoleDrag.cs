using UnityEngine;
using UnityEngine.EventSystems;

namespace Galaxy
{
    public sealed class ConsoleDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        // Track the top left of either surface, independently for planet and space.
        internal Vector2[] positions={new Vector2(14f,-180f),new Vector2(360f,-150f)};
        internal RectTransform panel;
        Vector2 offset;
        int dragging=-1;
        int View {get{return GalaxyView.Active?1:0;}}
        internal bool Active {get{return dragging>=0;}}
        public void OnBeginDrag(PointerEventData e)
        {
            Vector2 point;
            if(e.button!=PointerEventData.InputButton.Left || !Local(e,out point)) return;
            dragging=View;
            e.eligibleForClick=false;
            // BeginDrag is sent after crossing the threshold. Use the press
            // location so a one-frame flick moves by the full distance.
            Vector2 start;
            if(e.pressPosition!=Vector2.zero && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)panel.parent,e.pressPosition,e.pressEventCamera,out start)) point=start;
            offset=panel.anchoredPosition-point;
        }
        bool Local(PointerEventData e,out Vector2 point)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)panel.parent,e.position,e.pressEventCamera,out point);
        }
        public void OnDrag(PointerEventData e)
        {
            Vector2 point;
            if(dragging!=View || !Local(e,out point)) return;
            e.eligibleForClick=false;
            positions[dragging]=Clamp(point+offset);
            Refresh();
        }
        public void OnEndDrag(PointerEventData e){dragging=-1;}
        void OnDisable(){dragging=-1;}
        Vector2 Clamp(Vector2 pos)
        {
            var size=((RectTransform)panel.parent).rect.size;
            float toolbar=GalaxyView.Active?4f:Mathf.Min(216f,size.y*.19f);
            float minY=panel.rect.height+toolbar-size.y;
            return new Vector2(Mathf.Clamp(pos.x,4f,Mathf.Max(4f,size.x-panel.rect.width-4f)),
                Mathf.Clamp(pos.y,Mathf.Min(-4f,minY),-4f));
        }
        internal void Refresh()
        {
            if(dragging!=View) dragging=-1;
            var target=Clamp(positions[View]);
            if(panel.anchoredPosition!=target) panel.anchoredPosition=target;
        }
    }
}
