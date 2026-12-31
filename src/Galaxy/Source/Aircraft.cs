using System;
using HarmonyLib;
using UnityEngine;

namespace Galaxy
{
    internal static class Aircraft
    {
        internal static bool IsPlane(Actor a)
        {
            if(a==null || a.asset==null || !a.asset.flying) return false;
            var m=VehicleUnits.Identify(a);
            return m!=null && m.kind==Arsenal.Air;
        }

        const string HeightKey="galaxy_flight_height";

        [HarmonyPatch(typeof(Actor),"prepareForSave")]
        static class SaveAltitude
        {
            static void Prefix(Actor __instance){
                if(IsPlane(__instance)) __instance.data.set(HeightKey,__instance.position_height);
            }
        }
        [HarmonyPatch(typeof(Actor),"loadFromSave")]
        static class RestoreAltitude
        {
            static void Postfix(Actor __instance){
                if(!IsPlane(__instance)) return;
                float height;
                __instance.data.get(HeightKey,out height,10f);
                __instance.setFlying(true);
                __instance.hitbox_bonus_height=1f;
                __instance.position_height=Mathf.Clamp(height,0f,16f);
            }
        }

        // Gravity is disabled for flight. Finish the descent before the
        // game's normal death animation checks whether the unit has landed.
        [HarmonyPatch(typeof(Actor),"updateDeadAnimation")]
        static class Descent
        {
            static void Prefix(Actor __instance,float pElapsed){
                if(IsPlane(__instance)) __instance.position_height=Mathf.MoveTowards(__instance.position_height,0f,16f*pElapsed);
            }
        }

        // WorldBox uses position_height for shadows, projectiles and tile contact.
        // update_z is disabled only for these assets, so gravity cannot ground them.
        [HarmonyPatch(typeof(Actor),"updateParallelChecks")]
        static class Altitude
        {
            static void Prefix(Actor __instance,float pElapsed)
            {
                var a=__instance;
                if(!IsPlane(a) || !a.isAlive() || a.is_in_magnet || a.under_forces) return;
                if(!a.isFlying()) a.setFlying(true);
                float cruise=10f+(a.id%4)*1.5f;
                float target=a.has_attack_target?7f:cruise;
                a.position_height=Mathf.MoveTowards(a.position_height,target,6f*pElapsed);
                a.hitbox_bonus_height=1f;
            }
        }

        // Flying already yields a one-step path in ActorMove. Consume that
        // step without walking on the destination, including lava and ocean.
        [HarmonyPatch(typeof(Actor),"updatePathMovement")]
        static class Direct
        {
            static bool Prefix(Actor __instance)
            {
                var a=__instance;
                if(!IsPlane(a) || !a.isFollowingLocalPath()) return true;
                var t=a.current_path[a.current_path_index++];
                if(t==null){a.stopMovement();return false;}
                a.setIsMoving();
                a._next_step_tile=t;
                a.dirty_current_tile=true;
                a.next_step_position=new Vector2(t.posV3.x,t.posV3.y);
                return false;
            }
        }

        // Scale only the native movement budget, once per tick, so cached
        // speed, terrain modifiers and recursive path steps remain intact.
        [HarmonyPatch(typeof(Actor),"u10_checkSmoothMovement")]
        static class GroundSpeed
        {
            static void Prefix(Actor __instance,ref float pElapsed)
            {
                var model=VehicleUnits.Identify(__instance);
                if(model!=null && model.kind==Arsenal.Land)
                    pElapsed*=Patrol.GroundMultiplier(model.era);
            }
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Actor,Patrol> routes=
            new System.Runtime.CompilerServices.ConditionalWeakTable<Actor,Patrol>();

        // This main-thread phase runs for stationary actors as well. The
        // native movement batch only includes actors already following a path.
        [HarmonyPatch(typeof(Actor),"b6_updateAI")]
        static class Escort
        {
            static bool CanFly(Actor a)
            {
                return IsPlane(a) && a.isAlive() && !a.is_immovable && !a.is_unconscious &&
                    !a._has_status_possessed && !a.is_in_magnet && !a.under_forces &&
                    !a.isInsideSomething() && !Config.paused;
            }
            static bool Prefix(Actor __instance)
            {
                // Target acquisition runs earlier in b2/b3. Do not let idle
                // citizen tasks send an unassigned plane indoors or park it.
                return !CanFly(__instance) || __instance.has_attack_target;
            }
            static void Postfix(Actor __instance,float pElapsed)
            {
                var a=__instance;
                if(!CanFly(a) || pElapsed<=0)return;
                var patrol=routes.GetOrCreateValue(a);
                bool attacking=a.has_attack_target && a.attack_target!=null && a.attack_target.isAlive();
                // Native pursuit and player orders retain their destination.
                if(a.is_moving && !attacking)a.stopMovement();
                if(a.is_moving && !a._update_done && a._current_combined_movement_speed>0 &&
                   (a.next_step_position-a.current_position).sqrMagnitude>.0001f){
                    patrol.anchored=false;
                    return;
                }
                if(a.is_moving && !a._update_done)a.stopMovement();
                var captain=a.army!=null && a.army.hasCaptain()?a.army.getCaptain():null;
                bool escort=captain!=null && captain!=a && captain.isAlive();
                var pos=a.current_position;
                var center=attacking?a.attack_target.current_position:escort?captain.current_position:pos;
                float speed=Mathf.Max(4f,a.stats["speed"]*.4f*SimGlobals.m.unit_speed_multiplier);
                float x,y;
                patrol.Step(a.id,pos.x,pos.y,center.x,center.y,attacking || escort,
                    speed,pElapsed,MapBox.width,MapBox.height,out x,out y);
                a.current_position=new Vector2(x,y);
                a.dirty_current_tile=true;
            }
        }
    }
}
