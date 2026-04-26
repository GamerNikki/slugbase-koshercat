using System;
using BepInEx;
using UnityEngine;
using SlugBase.Features;
using static SlugBase.Features.FeatureTypes;
using System.Collections.Generic;
using MoreSlugcats;
using System.Reflection;


//On.Player.Jump += Player_Jump;
//On.Player.Die += Player_Die;
//On.Lizard.ctor += Lizard_ctor;
namespace SlugTemplate
{
    [BepInPlugin(MOD_ID, "Kosher Cat", "0.1.0")]
    class Plugin : BaseUnityPlugin
    {
        private const string MOD_ID = "stack256b.koshercat";

        public static readonly PlayerFeature<float> SuperJump = PlayerFloat("koshercat/super_jump");
        public static readonly PlayerFeature<bool> ExplodeOnDeath = PlayerBool("koshercat/explode_on_death");
        public static readonly GameFeature<float> MeanLizards = GameFloat("koshercat/mean_lizards");
        private bool starving = false;
        private float starvationTimer = 0f;
        private const float STARVATION_LIMIT = 10f; // seconds before death

        private float foodDrainTimer = 0f;
        private const float FOOD_DRAIN_INTERVAL = 10f; // seconds
        private float starvationSpeedFactor = 1f;
        private float waterTimer = 0f;
        private const float WATER_INTERVAL = 5f;





        // Add hooks
        public void OnEnable()
        {
            On.RainWorld.OnModsInit += Extras.WrapInit(LoadResources);
            On.Player.ctor += Player_ctor;
            On.Player.Update += Player_Update;   // <-- new
            On.Player.InitiateGraphicsModule += Player_InitiateGraphics; // <-- add this
        }


        // Load any resources, such as sprites or sounds
        private void LoadResources(RainWorld rainWorld)
        {
        }

        private void Player_ctor(On.Player.orig_ctor orig, Player self, AbstractCreature abstractCreature, World world)
        {
            orig(self, abstractCreature, world);

            // Only for Koshi
            if (self.slugcatStats.name.value == "Koshi")
            {
                // Give max food (set manually, e.g., 8 pips)
                int maxFood = 5;
                self.AddFood(maxFood);
            }
            if (self.slugcatStats.name.value == "YourRobotName")
            {
                int maxFood = self.MaxFoodInStomach;

                // Fill the meter completely at spawn
                self.AddFood(maxFood);
            }
        }

        // Implement MeanLizards
        private void Lizard_ctor(On.Lizard.orig_ctor orig, Lizard self, AbstractCreature abstractCreature, World world)
        {
            orig(self, abstractCreature, world);

            if(MeanLizards.TryGet(world.game, out float meanness))
            {
                self.spawnDataEvil = Mathf.Min(self.spawnDataEvil, meanness);
            }
        }


        private void Player_Update(On.Player.orig_Update orig, Player self, bool eu)
        {
            orig(self, eu);


            // Only run hunger system for active player
            if (self.room == null || !self.room.game.IsStorySession) return;
            if (self.isNPC || self != self.room.game.FirstRealizedPlayer) return;

            // --- KOSHI ONLY MECHANIC ---
            if (self.slugcatStats.name.value == "Koshi")
            {
                // --- FOOD DRAIN ---
                foodDrainTimer += Time.deltaTime;
                if (foodDrainTimer >= FOOD_DRAIN_INTERVAL)
                {
                    foodDrainTimer = 0f;

                    if (self.FoodInStomach > 0)
                    {
                        self.SubtractFood(1);
                    }
                }

                // --- STARVATION TIMER ---
                if (self.FoodInStomach <= 0)
                {
                    if (!starving)
                    {
                        starving = true;
                        starvationTimer = 0f;
                    }

                    starvationTimer += Time.deltaTime;

                    starvationSpeedFactor = Mathf.Clamp01(1f - (starvationTimer / STARVATION_LIMIT));

                    if (starvationTimer >= STARVATION_LIMIT)
                    {
                        self.Die();
                    }
                }
                else
                {
                    if (starving)
                    {
                        starving = false;
                        starvationTimer = 0f;
                        starvationSpeedFactor = 1f;
                    }
                }
            }
            // --- ROBOT WATER MECHANIC ---
            if (self.slugcatStats.name.value == "slugbot")
            {
                waterTimer += Time.deltaTime;

                if (waterTimer >= WATER_INTERVAL)
                {
                    waterTimer = 0f;

                    // If submerged in water
                    if (self.Submersion > 0.5f)
                    {
                        if (self.FoodInStomach > 0)
                        {
                            self.SubtractFood(1);
                        }
                    }
                    else // Not in water
                    {
                        if (self.FoodInStomach < self.MaxFoodInStomach)
                        {
                            self.AddFood(1);
                        }
                    }
                }

                if (self.FoodInStomach <= 0)
                {
                    if (self.Submersion > 0.5f)
                    {
                        self.Die();
                    }
                    else
                    {
                        self.stun = 40; // short shutdown flicker on land
                    }
                }
            }
        }
        private void RevivePlayer(Player self)
        {
            self.dead = false;
            self.stun = 80;
            self.airInLungs = 1f;

            starving = false;
            starvationTimer = 0f;
            starvationSpeedFactor = 1f;

            

            Logger.LogInfo("Koshi revived!");
        }

        private void Player_InitiateGraphics(On.Player.orig_InitiateGraphicsModule orig, Player self)
        {
            orig(self);

            if (self.slugcatStats.name.value == "Scugbit")
            {
                float scale = 0.4f;

                
                float circleRadius = 4f * scale; 

                
                self.bodyChunks[0].rad = circleRadius;
                self.bodyChunks[1].rad = circleRadius;

                
                self.bodyChunkConnections[0].distance = circleRadius * 2f;

                
                self.mainBodyChunk.mass *= 0.7f;

                
                if (self.graphicsModule is PlayerGraphics pg)
                {
                    var drawScale = typeof(PlayerGraphics)
                        .GetField("drawScale", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                    if (drawScale != null)
                    {
                        drawScale.SetValue(pg, new Vector2(scale, scale));
                    }
                }
            }
        }



        // Implement SuperJump
        private void Player_Jump(On.Player.orig_Jump orig, Player self)
        {
            orig(self);

            if (SuperJump.TryGet(self, out var power))
            {
                self.jumpBoost *= 1f + power;
            }
        }

        // Implement ExlodeOnDeath
        private void Player_Die(On.Player.orig_Die orig, Player self)
        {
            bool wasDead = self.dead;

            orig(self);

            if(!wasDead && self.dead
                && ExplodeOnDeath.TryGet(self, out bool explode)
                && explode)
            {
                // Adapted from ScavengerBomb.Explode
                var room = self.room;
                var pos = self.mainBodyChunk.pos;
                var color = self.ShortCutColor();
                room.AddObject(new Explosion(room, self, pos, 7, 250f, 6.2f, 2f, 280f, 0.25f, self, 0.7f, 160f, 1f));
                room.AddObject(new Explosion.ExplosionLight(pos, 280f, 1f, 7, color));
                room.AddObject(new Explosion.ExplosionLight(pos, 230f, 1f, 3, new Color(1f, 1f, 1f)));
                room.AddObject(new ExplosionSpikes(room, pos, 14, 30f, 9f, 7f, 170f, color));
                room.AddObject(new ShockWave(pos, 330f, 0.045f, 5, false));

                room.ScreenMovement(pos, default, 1.3f);
                room.PlaySound(SoundID.Bomb_Explode, pos);
                room.InGameNoise(new Noise.InGameNoise(pos, 9000f, self, 1f));
            }
        }
    }
}