using UnityEngine;

namespace DungeonGen
{
    internal sealed class RelicPickup : MonoBehaviour,IInteractable
    {
        internal string key;
        internal string identity;
        public string Prompt => FieldMaterials.Contents(key)!=null ? "Gather "+key : "Take "+key+(GearBook.Relic(key)?"   ·   Relic":key==TradeGoods.Ring?"   ·   Assayer’s scales":"   ·   Treasure");
        internal static Color Tint(string key) => key switch {
            GearBook.Heart=>new Color(.99f,.27f,.22f),
            GearBook.Cloister=>new Color(.95f,.79f,.4f),
            GearBook.Hour=>new Color(.45f,.93f,1),
            GearBook.Censer=>new Color(.94f,.4f,.15f),
            GearBook.Spring=>new Color(.33f,.6f,1),
            _=>new Color(.46f,.89f,.38f) };

        internal static void Place(Transform tray,string key)
        {
            var point=tray.position+tray.rotation*new Vector3(0,.625f,-.22f);
            Make(point,key).transform.SetParent(tray,true);
        }

        internal static bool Drop(Transform player,Possession item)
        {
            Vector3 start=player.position+Vector3.up*.12f;
            Vector3 dir=Vector3.ProjectOnPlane(player.forward,Vector3.up).normalized;
            int solid=LayerMask.GetMask("Default","Props","Doors");
            if(Physics.SphereCast(start,.14f,dir,out _,1,solid,QueryTriggerInteraction.Ignore) ||
                !Physics.Raycast(start+dir*.83f,Vector3.down,out var ground,2.25f,1,QueryTriggerInteraction.Ignore) ||
                ground.normal.y<.72f)return false;
            Make(ground.point+Vector3.up*.14f,item.key).identity=item.id;
            return true;
        }

        internal static RelicPickup Make(Vector3 point,string key)
        {
            if(TradeGoods.Model(key)!=null)return TradeGoods.Find(point,key);
            if(FieldMaterials.Contents(key)!=null)return FieldMaterials.Make(point,key);
            var gem=RecallJewel.Form(point,Tint(key));
            gem.name=key;
            // Chest meshes are imported at 100x. Position and size the jewel
            // in metres before it inherits the moving tray's transform.
            gem.transform.localScale=Vector3.one*.47f;
            gem.gameObject.layer=LayerMask.NameToLayer("Props");
            gem.GetComponent<Light>().enabled=false;
            var hit=gem.gameObject.AddComponent<SphereCollider>();
            hit.radius=.19f;
            hit.isTrigger=true;
            var pickup=gem.gameObject.AddComponent<RelicPickup>();
            pickup.key=key;
            return pickup;
        }
        void Update()
        {
            if(GearBook.Relic(key))transform.Rotate(Vector3.up,Time.deltaTime*32,Space.World);
            else if(key==TradeGoods.Ring)
            {
                var band=transform.GetChild(0);
                band.localPosition=Vector3.up*(.037f*Mathf.Sin(Time.time*2));
                band.localRotation=Quaternion.Euler(-16,Time.time*38,8);
            }
        }
        public void Interact(Transform user)
        {
            if(!isActiveAndEnabled || !user || user.GetComponentInParent<CampaignInventory>() is not CampaignInventory inventory)return;
            var parts=FieldMaterials.Contents(key);
            if(parts!=null ? !inventory.Gather(parts) : !inventory.TakeCharm(key,identity))return;
            if(TradeGoods.Model(key)!=null)inventory.Chime();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
