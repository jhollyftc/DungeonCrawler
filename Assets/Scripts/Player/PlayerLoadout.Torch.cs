using UnityEngine;

namespace DungeonGen
{
    public partial class PlayerLoadout
    {
        internal bool TorchSwinging { get; private set; }
        ViewmodelSway torchHand;
        float swingStart;
        bool struck;

        bool StartTorchSwing()
        {
            if(Current!=Slot.Torch || !torch || !torch.IsHeld || !CanStow ||
               (carry && carry.HandsBusy) || (TryGetComponent<PlayerGuard>(out var guard) && guard.IsGuarding))return false;
            if(!torchHand)
                foreach(var root in torchViewmodels)
                    if(root && (torchHand=root.GetComponentInParent<ViewmodelSway>()))break;
            if(!torchHand || !TryGetComponent<MeleeStamina>(out var stamina) || !stamina.Spend(14))return false;
            TorchSwinging=true;
            struck=false;
            swingStart=Time.time;
            return true;
        }

        void TickTorch()
        {
            if(!TorchSwinging && Current==Slot.Torch && Cursor.lockState==CursorLockMode.Locked &&
                Input.GetMouseButtonDown(0))StartTorchSwing();
            if(!TorchSwinging)return;
            float t=Time.time-swingStart;
            if(t>=.68f || Current!=Slot.Torch || (carry && carry.HandsBusy))
            {
                TorchSwinging=false;
                if(torchHand)torchHand.SetAttackPose(Vector3.zero,Quaternion.identity,0);
                return;
            }
            float draw=Mathf.SmoothStep(0,1,t/.19f);
            float cut=Mathf.SmoothStep(0,1,(t-.19f)/.2f);
            float reset=Mathf.SmoothStep(0,1,(t-.39f)/.29f);
            Vector3 offset=Vector3.Lerp(new Vector3(.115f,.055f,-.13f)*draw,
                new Vector3(-.39f,-.065f,.1f),cut)+Vector3.forward*(.22f*Mathf.Sin(cut*Mathf.PI));
            var rot=Vector3.Lerp(new Vector3(-15,17,-22)*draw,new Vector3(34,-32,56),cut);
            torchHand.SetAttackPose(offset*(1-reset),Quaternion.Euler(rot*(1-reset)),draw*(1-reset));
            if(struck || t<.306f)return;
            struck=true;
            var attack=GetComponent<MeleeAttack>();
            var eye=attack.aimSource?attack.aimSource:transform;
            attack.damage=4;
            attack.poiseDamage=15;
            attack.range=1.55f;
            attack.sweepRadius=.32f;
            attack.knockback=2;
            attack.blowDirectionOverride=eye.forward-eye.right*.6f;
            var tip=Physics.Raycast(eye.position,eye.forward,out var obstacle,attack.range,1,QueryTriggerInteraction.Ignore)
                ?obstacle.point:eye.position+eye.forward*attack.range;
            LimestoneGrotto.Element(WeaponDefinition.Power.Flame,eye.position+eye.forward*.25f,tip,gameObject);
            attack.OnHitLanded+=Ignite;
            try { attack.DoSweep(); }
            finally { attack.OnHitLanded-=Ignite; }
        }

        void Ignite(IDamageable target,DamageInfo hit)
        {
            if(target is not Health hp || hp.LastOutcome!=DamageOutcome.None ||
                (!hp.TryGetComponent<NpcBrain>(out _) && !hp.TryGetComponent<DungeonRat>(out _) && !hp.TryGetComponent<StoneToad>(out _) && !hp.TryGetComponent<ChestMimic>(out _)))return;
            CreatureElements.Apply(hp,WeaponDefinition.Power.Flame,WeaponDefinition.Edge.Ember,
                hit.point,gameObject,false,hp.LastDamage,2);
        }
    }
}
