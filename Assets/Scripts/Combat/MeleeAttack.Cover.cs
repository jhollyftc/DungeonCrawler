using UnityEngine;

namespace DungeonGen
{
    public partial class MeleeAttack
    {
        internal bool CoverAhead(float reach, out RaycastHit hit)
        {
            Vector3 start = transform.position + Vector3.up * Mathf.Clamp(originHeight,.38f,.72f);
            return Physics.Raycast(start,transform.forward,out hit,reach,losBlockMask,QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<DestructibleProp>() is { isActiveAndEnabled:true };
        }

        bool StrikeCover()
        {
            if (ownFaction != Faction.Dungeon || !CoverAhead(range+sweepRadius,out var hit)) return false;
            var prop = hit.collider.GetComponentInParent<DestructibleProp>();
            var hp = prop.GetComponent<Health>();
            if (hp.IsDead) return false;
            hitThisSwing.Clear();
            blowDirectionOverride = Vector3.zero;
            hitThisSwing.Add(prop.transform);
            landedThisSwing = 1;
            SceneryContact = hit;
            var ogre = GetComponent<OgreBodyLanguage>();
            bool slam = ogre && ogre.CurrentAttack == OgreBodyLanguage.Attack.Slam;
            var info = new DamageInfo {
                amount = ogre ? damage * 2 : damage, point = hit.point,
                direction = slam ? (transform.forward-Vector3.up*2).normalized : transform.forward,
                instigator = gameObject, type = DamageType.Melee, impulse = knockback
            };
            hp.TakeDamage(info);
            OnHitLanded?.Invoke(hp,info);
            if (!GetComponent<MeleeHitEffects>())
                SurfaceImpact.Spawn(prop.surfaceLibrary,Surface.Of(hit.collider),hit.point,info.direction,
                    playSfx:!hp.IsDead,victim:hp,damage:info.amount,strike:hit);
            return true;
        }

        // Secondary wave only affects destructible scenery. Player damage,
        // guarding and parrying remain the responsibility of the normal sweep.
        internal void BreakNearbyCover(Vector3 groundContact, bool slam)
        {
            float radius = slam ? 2.55f : 1.55f;
            Vector3 start = transform.position + Vector3.up*.36f;
            Vector3 center = groundContact + Vector3.up*.36f;
            int count = Physics.OverlapSphereNonAlloc(center,radius,coneScratch,hitMask,QueryTriggerInteraction.Ignore);
            for (int i=0;i<count;i++)
            {
                var c = coneScratch[i];
                if (!c || !c.enabled) continue;
                var prop = c.GetComponentInParent<DestructibleProp>();
                if (!prop || !prop.isActiveAndEnabled || hitThisSwing.Contains(prop.transform)) continue;
                Vector3 point = c.ClosestPoint(center);
                float distance = Vector3.Distance(point,center);
                if (distance > radius || Physics.Linecast(start,c.bounds.center, out var blocker,
                    losBlockMask,QueryTriggerInteraction.Ignore) &&
                    blocker.collider.GetComponentInParent<DestructibleProp>() != prop) continue;
                var hp = prop.GetComponent<Health>();
                if (hp.IsDead) continue;
                hitThisSwing.Add(prop.transform);
                var away = Vector3.ProjectOnPlane(c.bounds.center-center,Vector3.up).normalized;
                float strength = 1 - distance/radius;
                var info = new DamageInfo {
                    amount = Mathf.Lerp(5,slam ? 78 : 46,strength),
                    point = point, direction = (away - Vector3.up*.8f).normalized,
                    instigator = gameObject, type = DamageType.Melee, impulse = strength*5
                };
                hp.TakeDamage(info);
                if (!hp.IsDead && c.Raycast(new Ray(start,c.bounds.center-start),out var h,radius+2))
                    SurfaceImpact.Spawn(prop.surfaceLibrary,Surface.Of(c),h.point,info.direction,
                        victim:hp,damage:info.amount,strike:h);
            }
            DebrisCleanup.Scatter(center,transform.forward,slam ? 7 : 4);
        }
    }
}
