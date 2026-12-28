using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DungeonGen
{
    internal sealed class GearDrag : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler,IPointerEnterHandler,IPointerExitHandler
    {
        internal GearPanel panel;
        internal Pocket slot;
        internal Image highlight;
        internal string key;
        internal Possession item;
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            e.eligibleForClick=false;
            panel.Begin(this,e);
        }
        public void OnDrag(PointerEventData e)=>panel.Follow(this,e);
        public void OnEndDrag(PointerEventData e)=>panel.Release(this,e);
        public void OnPointerEnter(PointerEventData e)=>panel.Hover(this);
        public void OnPointerExit(PointerEventData e)=>panel.Hover(null);
        void OnDisable()=>panel?.Cancel(this);
    }

    internal sealed partial class GearPanel
    {
        readonly List<GearDrag> targets=new();
        RectTransform ghost;
        GearDrag origin;
        Text help;
        bool crafting=>bag.AtBench;

        void EnableDrag(UnityEngine.UI.Button button,Pocket slot,Possession item,string key)
        {
            var drag=button.gameObject.AddComponent<GearDrag>();
            drag.panel=this;
            drag.slot=slot;
            drag.item=item;
            drag.key=key;
            var area=(RectTransform)button.transform;
            drag.highlight=Box(area.anchoredPosition.x-area.sizeDelta.x/2,
                -area.anchoredPosition.y-area.sizeDelta.y/2,area.sizeDelta.x,area.sizeDelta.y,Color.clear);
            targets.Add(drag);
        }

        internal void Hover(GearDrag over)
        {
            if(origin || !help || feedback!=null)return;
            help.text=Hint();
            help.color=Muted;
            if(!over || over.item.Empty)return;
            string where=crafting?(ledger.stored.Contains(over.item)?"Stash":"Pack"):
                bag.Protected(over.item)?"Bound":"Unsecured";
            help.text=bag.WorkedName(over.item)+"     ·     "+where+"     ·     "+Portion.List(Recipes.Recover(over.item,ledger.Mark(over.item)));
            help.color=Ivory;
        }

        bool Accepts(GearDrag dest)
        {
            if(!dest || dest.panel!=this || dest==origin)return false;
            if(crafting)return dest.slot.rack==Rack.Offer && !origin.item.Empty;
            return bag.ValidateMove(origin.slot,dest.slot).Length==0;
        }

        internal void Begin(GearDrag source,PointerEventData e)
        {
            if(origin || !help || source.slot.rack==Rack.Offer)return;
            if(source.slot.Supply)
            {
                if(!stash || bag.Quantity(source.slot.index,source.slot.rack==Rack.Reserve)==0)return;
            }
            else if(source.item.Empty)return;
            origin=source;
            ghost=Rect("Moving "+source.key,0,0,88,88);
            ghost.anchorMin=ghost.anchorMax=new Vector2(.5f,.5f);
            var parent=page;
            page=ghost;
            Box(0,0,88,88,Gold);
            Box(2,2,84,84,Ink);
            Icon(source.item.Empty?source.key:source.item.Portrait,5,5,78);
            page=parent;
            Follow(source,e);
        }
        static GearDrag Under(PointerEventData e)
        {
            var hit=e.pointerCurrentRaycast.gameObject;
            return hit ? hit.GetComponentInParent<GearDrag>() : null;
        }
        internal void Follow(GearDrag source,PointerEventData e)
        {
            if(origin!=source || !ghost)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)root,e.position,e.pressEventCamera,out var p);
            ghost.anchoredPosition=p+new Vector2(14,-8);
            var over=Under(e);
            foreach(var dest in targets)
            {
                bool valid=Accepts(dest);
                dest.highlight.color=dest==source?C(3,9,12,156):
                    valid?C(83,230,192,(byte)(dest==over?88:26)):dest==over?C(228,105,64,80):Color.clear;
            }
            bool ok=Accepts(over);
            help.color=ok?Sea:Gold;
            help.text=!ok?"Release away from the highlighted slots to cancel.":
                crafting?"Release to review the salvage.":source.slot.Supply?"Release to transfer one "+GearBook.Title(source.key).ToLowerInvariant()+".":
                over.item.Empty?"Move "+source.item.Label+" here":"Swap "+source.item.Label+" and "+over.item.Label;
        }
        internal void Cancel(GearDrag source)
        {
            if(!source || origin!=source)return;
            origin=null;
            if(ghost)Object.Destroy(ghost.gameObject);
            foreach(var dest in targets)if(dest && dest.highlight)dest.highlight.color=Color.clear;
            if(help){help.text=feedback??Hint();help.color=feedback==null?Muted:Gold;}
        }
        internal void Release(GearDrag source,PointerEventData e)
        {
            if(origin!=source)return;
            var dest=Under(e);
            bool ok=Accepts(dest);
            Cancel(source);
            if(!ok)return;
            chosen=source.item;
            fixedKey=source.slot.Supply?source.key:null;
            if(crafting){confirm=true;feedback=null;Redraw();return;}
            string error=bag.Move(source.slot,dest.slot);
            if(error.Length==0)bag.Chime();
            Run(error);
        }
    }
}
