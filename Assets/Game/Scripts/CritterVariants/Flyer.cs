using UnityEngine;

namespace Game.Scripts.CritterVariants
{
    public class Flyer : Critter
    {
        private Vector3 deathFall;
        private bool hitFloor;
        private float deathFallTime;

        // A fall from the ceiling to the floor of a level, 12 m, takes 1.6 s: a body still falling after this is
        // caught on something, and lies where it is.
        private const float MaxDeathFallTime = 4.0f;

        private float GetInitialHeight()
        {
            return Tile.yScale * (z / 8.0f);
        }

        public override void Initialize(ushort[] objData, byte[] critterData)
        {
            base.Initialize(objData, critterData);
        }

        // this needs to be inserted into the GetPath() function
        protected override Vector3 AdjustWanderPoint(Tile tile)
        {
            Vector3 point = tile.GetCenter();

            float initialHeight = GetInitialHeight();
            
            float flyHeightBasedOnInitialHeight = point.y + initialHeight - initialTile.GetCenter().y;
            float flyHeightBasedOnFloorHeight = point.y + 1.5f;
            float currentHeight = transform.position.y;

            float targetHeight = currentHeight;
            if (targetHeight < flyHeightBasedOnFloorHeight)
            {
                targetHeight = flyHeightBasedOnFloorHeight;
            }
            if (targetHeight < initialHeight)
            {
                targetHeight = initialHeight;
            }
            if (targetHeight > flyHeightBasedOnInitialHeight)
            {
                targetHeight = flyHeightBasedOnInitialHeight;
            }
            // keep it away from the ceiling
            if (targetHeight > 12.0f - minCeilingDistance)
            {
                targetHeight = 12.0f - minCeilingDistance;
            }
 
            point.y = targetHeight;

            // never under a bridge's deck: from there a flyer cannot rise to a player on top
            point.y = Mathf.Max(point.y, GetLowestWanderY(tile));

            return point;
        }

        protected override void SetState(EState newState)
        {
            base.SetState(newState);

            switch (state)
            {
            case EState.Die:
                deathFall = Vector3.zero;
                deathFallTime = 0.0f;
                // The body falls past the player: killed at arm's length it touched him, and came to rest against
                // him or on his head. Once dead it has no collider (LieDead()).
                if (cachedCharacterController != null)
                {
                    int playerLayer = LayerMask.NameToLayer("Player");
                    if (playerLayer >= 0)
                    {
                        cachedCharacterController.excludeLayers |= (LayerMask)(1 << playerLayer);
                    }
                }
                break;
            }
        }
        
        public override void Update()
        {
            switch (state)
            {
            default:
                base.Update();
                break;
            case EState.Die:
                if (!hitFloor)
                {
                    // make the flyer fall down, and when it hits the ground, determine whether to splash/burn or play the impact
                
                    deathFall += WorldTime.DeltaTime * 9.81f * Vector3.down;
                    deathFallTime += WorldTime.DeltaTime;
                    CollisionFlags collisionFlags = cachedCharacterController.Move(deathFall * WorldTime.DeltaTime);
                    // Only what it lands on ends the fall. Any touch did, a wall's or the player's too, and the body
                    // lay dead in the air where it had died: a gazer killed over lava stayed above it.
                    if ((collisionFlags & CollisionFlags.Below) != 0 || deathFallTime > MaxDeathFallTime)
                    {
                        Tile t = LevelLoader.GetClosestTile(transform.position);
                        // The capsule's bottom is what lands, not the creature's origin: a gazer's is 0.3 m under
                        // its origin (CreatureBodies), so on the floor its origin was never close to it, and its
                        // body lay on lava and water.
                        Vector3 bottom = transform.position
                            + (cachedCharacterController.center.y - 0.5f * cachedCharacterController.height) * Vector3.up;
                        ETerrainType tt = CloseToFloor(bottom, t) ? t.GetFloorTerrain() : ETerrainType.Normal;
                        switch (tt)
                        {
                        case ETerrainType.Lava:
                            SpawnSplash(DataLoader.sDataLoader.lavaSplash, DataLoader.sDataLoader.lavaSplashParticle, deathFall);
                            Utils.PlayClipOccluded(DataLoader.sDataLoader.lavaBurn, transform.position);
                            Utils.DestroyCritter(this);
                            break;
                        case ETerrainType.Water:
                            SpawnSplash(DataLoader.sDataLoader.splash, DataLoader.sDataLoader.waterSplashParticle, deathFall);
                            Utils.DestroyCritter(this);
                            break;
                        default:
                            hitFloor = true;
                            if (cachedAnimator != null)
                            {
                                cachedAnimator.CrossFade("Death_HitFloor", 0.0f);
                            }
                            else
                            {
                                // the wisp has no animator and no clip to end its death: it is dead on the floor
                                // (since mod 2330 an area spell can kill it; it threw on every frame)
                                actionDone = true;
                            }
                            break;
                        }
                    }
                }
                else if (actionDone)
                {
                    SetState(EState.Dead);
                }
                break;
            }
        }
    }
}
