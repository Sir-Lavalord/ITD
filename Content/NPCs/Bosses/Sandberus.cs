using ITD.Content.Items.Accessories.Defensive.Defense;
using ITD.Content.Items.Other;
using ITD.Content.Items.Weapons.Ranger;
using ITD.Content.Projectiles.Hostile.Sandberus;
using ITD.Kinematics;
using ITD.Utilities;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using System;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.GameContent.ItemDropRules;

namespace ITD.Content.NPCs.Bosses;

[AutoloadBossHead]
public class Sandberus : ITDNPC
{
    public bool StandStill = false;

    private enum ActionState
    {
        Idle,
        Chasing,
        Cooking,
        Dashing,
        Leaping,
        Clawing,
        Roaring
    }

    private struct SandberusLeg
    {
        public int SpriteVariant;
        public bool IsHindLeg;
        public int PartnerIndex;
        public Vector2 HipOffset;
        public Color Tint;

        public KineChain Chain;
        public Vector2 FootPos;
        public Vector2 StepStart;
        public Vector2 StepTarget;
        public float StepProgress;
        public bool Stepping;
    }

    private struct SkullLimb
    {
        public Vector2 MountOffset;
        public Vector2 LocalOffset;
        public float Rotation;
    }

    private static readonly int[] WalkOrder = [3, 0, 2, 1];

    private static Asset<Texture2D> BodyTex;
    private static Asset<Texture2D> Head1Tex;
    private static Asset<Texture2D> Head2Tex;
    private static readonly Asset<Texture2D>[] UpLegTex = new Asset<Texture2D>[3];
    private static readonly Asset<Texture2D>[] LowLegTex = new Asset<Texture2D>[3];

    private bool prevToggleKey;

    private ActionState AI_State;
    private int StateTimer = 90;
    private const int ArenaSize = 1500;
    private int AttackCycle = 0;
    private int WrapCount = 0;
    private float JumpX = 0;
    private float JumpY = 0;
    private bool ValidTargets = true;

    private bool rigInitialized;
    private int lastDir = -1;
    private int walkTurn;
    private bool wasRunning;
    private float animTimer;
    private Vector2 bodyOffset;
    private float bodyRotation;
    private Vector2 lastBodyWorld;
    private readonly SandberusLeg[] legs = new SandberusLeg[4];
    private readonly SkullLimb[] skulls = new SkullLimb[2];

    private int FacingDir => NPC.spriteDirection == 0 ? -1 : NPC.spriteDirection;

    public override void SetStaticDefaultsSafe()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.TrailCacheLength[Type] = 5;
        NPCID.Sets.TrailingMode[Type] = 0;

        if (!Main.dedServ)
        {
            string basePath = Texture;
            if (ModContent.RequestIfExists<Texture2D>(basePath + "_Body", out var bodyAsset))
                BodyTex = bodyAsset;
            else
                BodyTex = TextureAssets.Npc[Type];

            Head1Tex = ModContent.Request<Texture2D>(basePath + "_Head1");
            Head2Tex = ModContent.Request<Texture2D>(basePath + "_Head2");
            for (int i = 0; i < 3; i++)
            {
                UpLegTex[i] = ModContent.Request<Texture2D>(basePath + "_UpLeg" + (i + 1));
                LowLegTex[i] = ModContent.Request<Texture2D>(basePath + "_LowLeg" + (i + 1));
            }
        }
    }

    public override void SetDefaults()
    {
        AI_State = ActionState.Chasing;
        NPC.damage = 30;
        NPC.width = 130;
        NPC.height = 110;
        NPC.defense = 2;
        NPC.lifeMax = 1000;
        NPC.knockBackResist = 0f;
        NPC.value = Item.buyPrice(gold: 4);
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.boss = true;
        NPC.npcSlots = 10f;
        if (!Main.dedServ)
        {
            Music = ITD.Instance.GetMusic("DuneBearer") ?? MusicID.Boss1;
        }
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Sandstorm.StartSandstorm();
            if (Math.Abs(Main.windSpeedCurrent) < 0.6f)
            {
                Main.windSpeedCurrent = Math.Sign(Main.windSpeedCurrent) * 0.6f;
                Main.windSpeedTarget = Main.windSpeedCurrent;
            }

            NPC.TargetClosest(false);
            NPC.ai[0] = Main.player[NPC.target].Center.X - ArenaSize / 2;
            NPC.ai[1] = Main.player[NPC.target].Center.X + ArenaSize / 2;
            Projectile.NewProjectile(NPC.GetSource_FromThis(), new Vector2(NPC.ai[0], NPC.Center.Y), Vector2.Zero, ModContent.ProjectileType<Dustnado>(), 0, 0, -1, NPC.whoAmI, -1f);
            Projectile.NewProjectile(NPC.GetSource_FromThis(), new Vector2(NPC.ai[1], NPC.Center.Y), Vector2.Zero, ModContent.ProjectileType<Dustnado>(), 0, 0, -1, NPC.whoAmI, 1f);
        }
    }

    public override void AI()
    {
        if (!Main.dedServ)
        {
            bool keyDown = Main.keyState.IsKeyDown(Keys.P);
            if (keyDown && !prevToggleKey)
            {
                StandStill = !StandStill;
                if (StandStill)
                    AI_State = ActionState.Idle;
                else if (AI_State == ActionState.Idle)
                    AI_State = ActionState.Chasing;
            }
            prevToggleKey = keyDown;
        }

        if (StandStill)
            AI_State = ActionState.Idle;

        if (ValidTargets && AI_State != ActionState.Idle)
        {
            if (NPC.Center.X < NPC.ai[0])
                WrapArena(NPC.ai[1], 1f);
            else if (NPC.Center.X > NPC.ai[1])
                WrapArena(NPC.ai[0], -1f);
        }

        switch (AI_State)
        {
            case ActionState.Idle:
                NPC.velocity.X *= 0.8f;
                if (Math.Abs(NPC.velocity.X) < 0.05f)
                    NPC.velocity.X = 0f;
                if (NPC.direction == 0)
                    NPC.direction = -1;
                NPC.spriteDirection = NPC.direction;
                break;

            case ActionState.Chasing:
                NPC.TargetClosest(false);
                NPC.direction = (NPC.Center.X < Main.player[NPC.target].Center.X).ToDirectionInt();
                NPC.spriteDirection = NPC.direction;
                NPC.velocity.X += NPC.direction * 0.1f;
                if (Math.Abs(NPC.velocity.X) > 3.5f)
                    NPC.velocity.X *= 0.9f;
                StepUp();
                break;

            case ActionState.Cooking:
                NPC.TargetClosest(false);
                NPC.direction = (NPC.Center.X < Main.player[NPC.target].Center.X).ToDirectionInt();
                NPC.spriteDirection = NPC.direction;
                NPC.velocity *= 0.9f;
                break;

            case ActionState.Dashing:
                if (NPC.collideX && StateTimer < 95)
                {
                    StateTimer = 1;
                    Main.LocalPlayer.GetITDPlayer().BetterScreenshake(20, 4, 4, false);
                    SoundEngine.PlaySound(SoundID.Item62, NPC.Center);
                }
                if (StateTimer > 20)
                {
                    NPC.velocity.X = NPC.direction * 15f;
                }
                else
                {
                    NPC.velocity.X *= 0.9f;
                    if (StateTimer == 1 && WrapCount < 3)
                    {
                        WrapCount++;
                        StateTimer = 116;
                        SoundEngine.PlaySound(SoundID.NPCDeath17, NPC.Center);
                        NPC.direction *= -1;
                        NPC.spriteDirection = NPC.direction;
                        if (Math.Sign(Main.windSpeedCurrent) != NPC.direction)
                        {
                            Main.windSpeedCurrent *= -1f;
                            Main.windSpeedTarget *= -1f;
                        }
                    }
                }
                StepUp();
                break;

            case ActionState.Leaping:
                if (StateTimer <= 10 && NPC.noTileCollide && ValidTargets)
                    NPC.noTileCollide = Collision.SolidCollision(NPC.position, NPC.width, NPC.height);
                if (!NPC.noTileCollide && NPC.velocity.Y == 0f)
                {
                    StateTimer = 1;
                    for (int i = 0; i < 20; i++)
                    {
                        int landingDust = Dust.NewDust(NPC.Center + new Vector2(-NPC.width, NPC.height * 0.5f), NPC.width * 2, 0, DustID.Dirt, 0f, 0f, 0, default, 1.5f);
                        Main.dust[landingDust].noGravity = true;
                        Main.dust[landingDust].velocity.Y = -5f * Main.rand.NextFloat();
                    }
                    for (int j = 0; j < 10; j++)
                    {
                        Vector2 position = NPC.Center + new Vector2(-NPC.width + (NPC.width * 0.2f * j), NPC.height * 0.5f);
                        Gore.NewGore(NPC.GetSource_FromThis(), position, Vector2.Zero, 61 + j % 3);
                    }
                    if (Main.expertMode && Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center + new Vector2(NPC.width, NPC.height * 0.5f), new Vector2(4f, -12f), ModContent.ProjectileType<SandBoulder>(), 15, 0, -1);
                        Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center + new Vector2(-NPC.width, NPC.height * 0.5f), new Vector2(-4f, -12f), ModContent.ProjectileType<SandBoulder>(), 15, 0, -1);
                        Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center + new Vector2(NPC.width * 0.5f, NPC.height * 0.5f), new Vector2(2f, -16f), ModContent.ProjectileType<SandBoulder>(), 15, 0, -1);
                        Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center + new Vector2(-NPC.width * 0.5f, NPC.height * 0.5f), new Vector2(-2f, -16f), ModContent.ProjectileType<SandBoulder>(), 15, 0, -1);
                    }

                    Main.LocalPlayer.GetITDPlayer().BetterScreenshake(20, 4, 4, false);
                    SoundEngine.PlaySound(SoundID.Item62, NPC.Center);
                }
                else if (StateTimer < 10)
                    StateTimer = 10;
                NPC.velocity.X = JumpX;
                NPC.velocity.Y = JumpY;
                JumpY += 0.3f;
                break;

            case ActionState.Clawing:
                if (StateTimer < 18 && Main.netMode != NetmodeID.MultiplayerClient)
                    SpikeAttack(20 - StateTimer);
                NPC.velocity *= 0.9f;
                break;

            case ActionState.Roaring:
                int RoarSkullCount = Main.expertMode ? 9 : 7;
                if ((StateTimer == 51 || StateTimer == 1) && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    for (int j = 0; j < RoarSkullCount; j++)
                    {
                        Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center, new Vector2(0f, 4f).RotatedBy(MathHelper.TwoPi / RoarSkullCount * j), ModContent.ProjectileType<SandberusSkull>(), 15, 0, -1);
                    }
                }
                if (StateTimer == 26 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    for (int j = 0; j < RoarSkullCount; j++)
                    {
                        Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center, new Vector2(0f, 4f).RotatedBy(MathHelper.TwoPi / RoarSkullCount * (j + 0.5f)), ModContent.ProjectileType<SandberusSkull>(), 15, 0, -1);
                    }
                }
                break;
        }

        if (Math.Abs(NPC.velocity.X) > 2f && NPC.collideY)
        {
            int dust = Dust.NewDust(NPC.position + new Vector2(0f, NPC.height), NPC.width, 0, DustID.Dirt, 0f, 0f, 0, default, 1.5f);
            Main.dust[dust].noGravity = true;
            Main.dust[dust].velocity.X = NPC.velocity.X * 0.5f;
            Main.dust[dust].velocity.Y = -2f * Main.rand.NextFloat();
        }

        if (!Main.dedServ)
            UpdateRig();

        if (AI_State != ActionState.Idle)
        {
            StateTimer--;
            if (StateTimer == 0)
                StateSwitch();
        }
    }

    private void WrapArena(float targetX, float dirSign)
    {
        for (int k = 0; k < 30; k++)
        {
            int dust = Dust.NewDust(NPC.position + new Vector2(NPC.width / 2, 0), 0, NPC.height, DustID.Dirt, 0f, 0f, 0, default, 3f);
            Main.dust[dust].noGravity = true;
            Main.dust[dust].velocity.X = dirSign * Main.rand.NextFloat(10f, 40f);
            Main.dust[dust].velocity.Y = 0;
        }
        SoundEngine.PlaySound(SoundID.Item69, NPC.Center);
        if (Main.expertMode && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center, new Vector2(14f * dirSign, -4f), ModContent.ProjectileType<SandberusSkull>(), 15, 0, -1);
            Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center, new Vector2(12f * dirSign, -6f), ModContent.ProjectileType<SandberusSkull>(), 15, 0, -1);
            Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center, new Vector2(14f * dirSign, 4f), ModContent.ProjectileType<SandberusSkull>(), 15, 0, -1);
            Projectile.NewProjectile(NPC.GetSource_FromThis(), NPC.Center, new Vector2(12f * dirSign, 6f), ModContent.ProjectileType<SandberusSkull>(), 15, 0, -1);
        }

        NPC.TargetClosest(false);
        Vector2 oldBottom = NPC.Bottom;
        float destBottomY = Main.player[NPC.target].Bottom.Y;
        int tileX = Math.Clamp((int)(targetX / 16f), 10, Main.maxTilesX - 10);
        Point searchOrigin = new(tileX, Math.Clamp((int)(destBottomY / 16f), 10, Main.maxTilesY - 10));
        int groundTileY = SpikeAttackFindBestY(ref searchOrigin, tileX);
        if (WorldGen.ActiveAndWalkableTile(tileX, groundTileY))
            destBottomY = groundTileY * 16f;

        NPC.Bottom = new Vector2(targetX, destBottomY);
        NPC.velocity.Y = 0f;
        NPC.gfxOffY = 0f;

        if (rigInitialized)
        {
            Vector2 delta = NPC.Bottom - oldBottom;
            lastBodyWorld += delta;
            for (int i = 0; i < 4; i++)
            {
                legs[i].FootPos += delta;
                legs[i].StepStart += delta;
                legs[i].StepTarget += delta;
                legs[i].Chain?.Shift(delta);
            }
        }

        for (int i = 0; i < NPC.oldPos.Length; i++)
            NPC.oldPos[i] = Vector2.Zero;
    }

    private Vector2 GetRestBodyWorld(int dir)
    {
        float groundY = NPC.Bottom.Y + NPC.gfxOffY;
        return new Vector2(NPC.Bottom.X - 9.5f * dir, groundY - 82f);
    }

    private static void GetLimbLengths(int variant, out float upperLen, out float lowerLen)
    {
        if (variant == 0)
        {
            upperLen = 22f;
            lowerLen = 30.5f;
        }
        else if (variant == 1)
        {
            upperLen = 26f;
            lowerLen = 27.5f;
        }
        else
        {
            upperLen = 28.5f;
            lowerLen = 26.5f;
        }
    }

    private static float FindGroundY(float worldX, float fallbackY)
    {
        float clampedX = Math.Clamp(worldX, 160f, (Main.maxTilesX - 10) * 16f);
        float clampedY = Math.Clamp(fallbackY - 32f, 160f, (Main.maxTilesY - 10) * 16f);
        var ray = Helpers.QuickRaycast(new Vector2(clampedX, clampedY), Vector2.UnitY, maxDistTiles: 5f);
        if (ray.Hit && Math.Abs(ray.End.Y - fallbackY) <= 36f)
            return ray.End.Y;
        return fallbackY;
    }

    private void InitializeRig()
    {
        int dir = FacingDir;
        lastDir = dir;
        walkTurn = 0;
        wasRunning = false;
        bodyOffset = Vector2.Zero;
        bodyRotation = 0f;

        legs[0] = new SandberusLeg
        {
            SpriteVariant = 0,
            IsHindLeg = false,
            PartnerIndex = 1,
            HipOffset = new Vector2(49f, 29.5f),
            Tint = Color.White
        };

        legs[1] = new SandberusLeg
        {
            SpriteVariant = 1,
            IsHindLeg = false,
            PartnerIndex = 0,
            HipOffset = new Vector2(30f, 28f),
            Tint = Color.White
        };

        legs[2] = new SandberusLeg
        {
            SpriteVariant = 2,
            IsHindLeg = true,
            PartnerIndex = 3,
            HipOffset = new Vector2(-18.5f, 28f),
            Tint = Color.White
        };

        legs[3] = new SandberusLeg
        {
            SpriteVariant = 2,
            IsHindLeg = true,
            PartnerIndex = 2,
            HipOffset = new Vector2(10.5f, 28f),
            Tint = new Color(45, 7, 14)
        };

        Vector2 restBody = GetRestBodyWorld(dir);
        lastBodyWorld = restBody;
        float groundY = NPC.Bottom.Y + NPC.gfxOffY;

        for (int i = 0; i < 4; i++)
        {
            bool isHind = legs[i].IsHindLeg;
            GetLimbLengths(legs[i].SpriteVariant, out float upperLen, out float lowerLen);

            Vector2 hip = restBody + new Vector2(legs[i].HipOffset.X * dir, legs[i].HipOffset.Y);
            float restFootX = restBody.X + (isHind ? legs[i].HipOffset.X - 7.5f : legs[i].HipOffset.X) * dir;
            Vector2 foot = new(restFootX, FindGroundY(restFootX, groundY));

            KineLimb upper = new(upperLen, () => -1.55f, () => 1.55f);
            KineLimb lower = isHind
                ? new(lowerLen, () => FacingDir == -1 ? 0.05f : -1.75f, () => FacingDir == -1 ? 1.75f : -0.05f)
                : new(lowerLen, () => FacingDir == -1 ? -1.75f : 0.05f, () => FacingDir == -1 ? -0.05f : 1.75f);

            KineChain chain = new(hip.X, hip.Y, upper, lower)
            {
                rootAngle = MathHelper.PiOver2,
                bendDirection = isHind ? -dir : dir
            };
            chain.GenUpdate(foot);

            legs[i].Chain = chain;
            legs[i].FootPos = foot;
            legs[i].StepStart = foot;
            legs[i].StepTarget = foot;
            legs[i].StepProgress = 1f;
            legs[i].Stepping = false;
        }

        skulls[0] = new SkullLimb
        {
            MountOffset = new Vector2(36.5f, 5f),
            LocalOffset = Vector2.Zero,
            Rotation = 0f
        };

        skulls[1] = new SkullLimb
        {
            MountOffset = new Vector2(46f, -22.5f),
            LocalOffset = Vector2.Zero,
            Rotation = 0f
        };

        rigInitialized = true;
    }

    private void MirrorRig(int dir)
    {
        float pivotX = NPC.Bottom.X;
        Vector2 restBody = GetRestBodyWorld(dir);
        lastBodyWorld = restBody + bodyOffset;
        walkTurn = 0;
        wasRunning = false;

        for (int i = 0; i < 4; i++)
        {
            legs[i].FootPos.X = pivotX * 2f - legs[i].FootPos.X;
            legs[i].StepStart.X = pivotX * 2f - legs[i].StepStart.X;
            legs[i].StepTarget.X = pivotX * 2f - legs[i].StepTarget.X;
            legs[i].Stepping = false;
            legs[i].StepProgress = 1f;

            KineChain chain = legs[i].Chain;
            if (chain != null)
            {
                chain.basePoint = lastBodyWorld + new Vector2(legs[i].HipOffset.X * dir, legs[i].HipOffset.Y);
                chain.bendDirection = legs[i].IsHindLeg ? -dir : dir;
                for (int j = 0; j < chain.joints.Length; j++)
                    chain.joints[j].X = pivotX * 2f - chain.joints[j].X;
            }
        }
    }

    private void BeginGallop(int dir, float moveSign, Vector2 restBody, float groundY)
    {
        for (int i = 0; i < 4; i++)
        {
            float hipX = restBody.X + legs[i].HipOffset.X * dir;
            if (!legs[i].IsHindLeg)
            {
                float targetX = hipX + 28f * moveSign;
                Vector2 target = new(targetX, FindGroundY(targetX, groundY));
                legs[i].Stepping = true;
                legs[i].StepProgress = i == 0 ? 0.15f : 0f;
                legs[i].StepStart = new Vector2(hipX - 24f * moveSign, groundY);
                legs[i].StepTarget = target;
            }
            else
            {
                float startX = hipX + (i == 2 ? 20f : 24f) * moveSign;
                legs[i].Stepping = false;
                legs[i].StepProgress = 1f;
                legs[i].FootPos = new Vector2(startX, FindGroundY(startX, groundY));
                legs[i].StepStart = legs[i].FootPos;
                legs[i].StepTarget = legs[i].FootPos;
            }
        }
    }

    private void UpdateRig()
    {
        if (!rigInitialized)
            InitializeRig();

        int dir = FacingDir;
        if (dir != lastDir)
        {
            MirrorRig(dir);
            lastDir = dir;
        }

        float speedX = Math.Abs(NPC.velocity.X);
        float walkBlend = Math.Clamp(speedX / 1.5f, 0f, 1f);
        float runBlend = MathHelper.SmoothStep(0f, 1f, Math.Clamp((speedX - 5.5f) / 5.5f, 0f, 1f));
        animTimer += 0.05f;

        float frontAvgY = (legs[0].FootPos.Y + legs[1].FootPos.Y) * 0.5f;
        float hindAvgY = (legs[2].FootPos.Y + legs[3].FootPos.Y) * 0.5f;
        float footPitch = Math.Clamp((frontAvgY - hindAvgY) * 0.005f, -0.1f, 0.1f) * dir;

        Vector2 targetBodyOffset = Vector2.Zero;
        float targetBodyRot = 0f;
        Vector2 skull0Target = Vector2.Zero;
        Vector2 skull1Target = Vector2.Zero;
        float skull0Rot = 0f;
        float skull1Rot = 0f;

        switch (AI_State)
        {
            case ActionState.Idle:
                skull0Target = new Vector2(0f, MathF.Sin(animTimer) * 0.5f);
                skull1Target = new Vector2(0f, MathF.Sin(animTimer - 0.5f) * 1f);
                break;

            case ActionState.Chasing:
                if (speedX >= 0.1f)
                {
                    targetBodyOffset = new Vector2(dir * 1f * walkBlend, 6f * walkBlend);
                    targetBodyRot = footPitch * 0.5f * walkBlend;
                    skull0Target = new Vector2(dir * 1f * walkBlend, 0.5f * walkBlend);
                    skull1Target = new Vector2(dir * 1.5f * walkBlend, 1f * walkBlend);
                    skull0Rot = footPitch * 0.3f * walkBlend;
                    skull1Rot = footPitch * 0.45f * walkBlend;
                }
                break;

            case ActionState.Cooking:
                {
                    float t = 1f - StateTimer / 35f;
                    targetBodyOffset = new Vector2(-dir * 3.5f * t, 6f * t);
                    targetBodyRot = -0.05f * t * dir;
                    skull0Target = new Vector2(-dir * 1.5f * t, 1.5f * t);
                    skull1Target = new Vector2(-dir * 2.5f * t, 2.5f * t);
                    skull0Rot = -0.05f * t * dir;
                    skull1Rot = -0.1f * t * dir;
                }
                break;

            case ActionState.Dashing:
                if (StateTimer > 20)
                {
                    targetBodyOffset = new Vector2(dir * MathHelper.Lerp(1f, 4f, runBlend), MathHelper.Lerp(6f, 8f, runBlend));
                    targetBodyRot = footPitch;
                    skull0Target = new Vector2(dir * 3.5f * runBlend, 1f * runBlend);
                    skull1Target = new Vector2(dir * 4.5f * runBlend, 1.5f * runBlend);
                    skull0Rot = (0.05f * dir + footPitch * 0.5f) * runBlend;
                    skull1Rot = (0.05f * dir + footPitch * 0.7f) * runBlend;
                }
                else
                {
                    targetBodyOffset = new Vector2(-dir * 4.5f, 7f);
                    targetBodyRot = -0.05f * dir;
                    skull0Target = new Vector2(-dir * 1.5f, -1f);
                    skull1Target = new Vector2(-dir * 2.5f, -1.5f);
                }
                break;

            case ActionState.Leaping:
                {
                    float pitch = Math.Clamp(NPC.velocity.Y * 0.02f, -0.2f, 0.2f) * dir;
                    targetBodyRot = pitch;
                    skull0Target = new Vector2(dir * 1.5f, Math.Clamp(NPC.velocity.Y * 0.15f, -2f, 2f));
                    skull1Target = new Vector2(dir * 2.5f, Math.Clamp(NPC.velocity.Y * 0.25f, -3f, 3f));
                    skull0Rot = pitch * 1.05f;
                    skull1Rot = pitch * 1.1f;
                }
                break;

            case ActionState.Clawing:
                {
                    float clawT = 1f - StateTimer / 20f;
                    float swipe = MathF.Sin(clawT * MathHelper.Pi);
                    targetBodyOffset = new Vector2(dir * 4.5f * swipe, 6f * swipe);
                    targetBodyRot = 0.05f * swipe * dir;
                    skull0Target = new Vector2(dir * 2.5f * swipe, 1.5f * swipe);
                    skull1Target = new Vector2(dir * 4f * swipe, 2f * swipe);
                }
                break;

            case ActionState.Roaring:
                {
                    float roarT = 1f - StateTimer / 55f;
                    float env = MathF.Sin(roarT * MathHelper.Pi);
                    float burst = (StateTimer == 51 || StateTimer == 26 || StateTimer == 1) ? 1f : 0f;
                    targetBodyOffset = new Vector2(-dir * 2.5f * env, -2f * env);
                    targetBodyRot = -0.05f * env * dir;
                    skull0Target = new Vector2(dir * (3.5f * env + 2.5f * burst), -3.5f * env);
                    skull1Target = new Vector2(dir * (5f * env + 4f * burst), -5f * env);
                    skull0Rot = (-0.15f * env - 0.1f * burst) * dir;
                    skull1Rot = (-0.2f * env - 0.1f * burst) * dir;
                }
                break;
        }

        bodyOffset = Vector2.Lerp(bodyOffset, targetBodyOffset, 0.35f);
        bodyRotation = MathHelper.Lerp(bodyRotation, targetBodyRot, 0.35f);

        skulls[0].LocalOffset = Vector2.Lerp(skulls[0].LocalOffset, skull0Target, 0.45f);
        skulls[1].LocalOffset = Vector2.Lerp(skulls[1].LocalOffset, skull1Target, 0.45f);
        skulls[0].Rotation = MathHelper.Lerp(skulls[0].Rotation, bodyRotation * 0.85f + skull0Rot, 0.45f);
        skulls[1].Rotation = MathHelper.Lerp(skulls[1].Rotation, bodyRotation * 0.85f + skull1Rot, 0.45f);

        UpdateLegs(dir, speedX, walkBlend);
    }

    private void UpdateLegs(int dir, float speedX, float walkBlend)
    {
        Vector2 restBody = GetRestBodyWorld(dir);
        Vector2 bodyWorld = restBody + bodyOffset;
        lastBodyWorld = bodyWorld;
        float groundY = NPC.Bottom.Y + NPC.gfxOffY;

        bool locomotion = AI_State == ActionState.Idle || AI_State == ActionState.Chasing || (AI_State == ActionState.Dashing && StateTimer > 20);
        bool running = locomotion && speedX > 5.5f;
        float moveSign = speedX >= 0.1f ? Math.Sign(NPC.velocity.X) : dir;

        if (!locomotion)
        {
            wasRunning = false;
            for (int i = 0; i < 4; i++)
            {
                Vector2 hip = bodyWorld + new Vector2(legs[i].HipOffset.X * dir, legs[i].HipOffset.Y).RotatedBy(bodyRotation);
                float restFootX = restBody.X + (legs[i].IsHindLeg ? legs[i].HipOffset.X - 7.5f : legs[i].HipOffset.X) * dir;
                legs[i].Stepping = false;
                legs[i].StepProgress = 1f;
                Vector2 actionFoot = GetActionFootTarget(i, dir, hip, restFootX, groundY);
                legs[i].FootPos = Vector2.Lerp(legs[i].FootPos, actionFoot, 0.35f);
            }
        }
        else if (speedX < 0.1f)
        {
            wasRunning = false;
            for (int i = 0; i < 4; i++)
            {
                float restFootX = restBody.X + (legs[i].IsHindLeg ? legs[i].HipOffset.X - 7.5f : legs[i].HipOffset.X) * dir;
                Vector2 idleRay = new(restFootX, FindGroundY(restFootX, groundY));
                legs[i].Stepping = false;
                legs[i].StepProgress = 1f;
                legs[i].FootPos = Vector2.Lerp(legs[i].FootPos, idleRay, 0.25f);
            }
        }
        else if (running)
        {
            if (!wasRunning)
            {
                BeginGallop(dir, moveSign, restBody, groundY);
                wasRunning = true;
            }

            float swingSpeed = Math.Clamp(speedX / 270f, 0.04f, 0.06f);
            float pushSpeed = speedX * 0.25f;

            for (int i = 0; i < 4; i++)
            {
                float hipX = restBody.X + legs[i].HipOffset.X * dir;
                float reachAhead = legs[i].IsHindLeg ? 22f : 28f;
                float rearLimit = legs[i].IsHindLeg ? -28f : -24f;
                float liftHeight = legs[i].IsHindLeg ? 16f : 18f;
                float targetX = hipX + reachAhead * moveSign;
                Vector2 rayPos = new(targetX, FindGroundY(targetX, groundY));

                if (legs[i].Stepping)
                {
                    legs[i].StepStart.X += NPC.velocity.X;
                    legs[i].StepTarget = rayPos;
                    legs[i].StepProgress += swingSpeed;
                    if (legs[i].StepProgress >= 1f)
                    {
                        legs[i].StepProgress = 1f;
                        legs[i].Stepping = false;
                        legs[i].FootPos = rayPos;
                    }
                    else
                    {
                        float s = MathHelper.SmoothStep(0f, 1f, legs[i].StepProgress);
                        legs[i].FootPos = Vector2.Lerp(legs[i].StepStart, legs[i].StepTarget, s) - new Vector2(0f, MathF.Sin(legs[i].StepProgress * MathHelper.Pi) * liftHeight);
                    }
                }
                else
                {
                    legs[i].FootPos.X += NPC.velocity.X - pushSpeed * moveSign;
                    float relX = (legs[i].FootPos.X - hipX) * moveSign;
                    if (relX < rearLimit)
                    {
                        legs[i].FootPos.X = hipX + rearLimit * moveSign;
                        relX = rearLimit;
                    }
                    legs[i].FootPos.Y = MathHelper.Lerp(legs[i].FootPos.Y, FindGroundY(legs[i].FootPos.X, groundY), 0.6f);

                    if (relX <= rearLimit + 0.5f)
                    {
                        bool canLift;
                        if (i == 0)
                            canLift = !legs[2].Stepping || legs[2].StepProgress >= 0.75f;
                        else if (i == 2)
                            canLift = !legs[0].Stepping || legs[0].StepProgress >= 0.75f;
                        else if (i == 1)
                            canLift = !legs[0].Stepping || legs[0].StepProgress >= 0.12f;
                        else
                            canLift = !legs[2].Stepping || legs[2].StepProgress >= 0.12f;

                        if (canLift)
                        {
                            legs[i].Stepping = true;
                            legs[i].StepProgress = 0f;
                            legs[i].StepStart = legs[i].FootPos;
                            legs[i].StepTarget = rayPos;
                        }
                    }
                }
            }
        }
        else
        {
            if (wasRunning)
            {
                wasRunning = false;
                for (int i = 0; i < 4; i++)
                {
                    legs[i].Stepping = false;
                    legs[i].StepProgress = 1f;
                }
            }

            float walkHalfStride = 20f * walkBlend;
            float walkSwingSpeed = Math.Clamp(speedX / 35f, 0.04f, 0.12f);
            float walkLift = 11f * walkBlend;
            bool anyStepping = false;

            for (int i = 0; i < 4; i++)
            {
                float hipX = restBody.X + (legs[i].IsHindLeg ? legs[i].HipOffset.X - 2f : legs[i].HipOffset.X) * dir;
                float targetX = hipX + walkHalfStride * moveSign;
                Vector2 rayPos = new(targetX, FindGroundY(targetX, groundY));

                if (legs[i].Stepping)
                {
                    legs[i].StepStart.X += NPC.velocity.X * 0.55f;
                    legs[i].StepTarget = rayPos;
                    legs[i].StepProgress += walkSwingSpeed;
                    if (legs[i].StepProgress >= 1f)
                    {
                        legs[i].StepProgress = 1f;
                        legs[i].Stepping = false;
                        legs[i].FootPos = rayPos;
                    }
                    else
                    {
                        float s = MathHelper.SmoothStep(0f, 1f, legs[i].StepProgress);
                        legs[i].FootPos = Vector2.Lerp(legs[i].StepStart, legs[i].StepTarget, s) - new Vector2(0f, MathF.Sin(legs[i].StepProgress * MathHelper.Pi) * walkLift);
                        anyStepping = true;
                    }
                }
                else
                {
                    legs[i].FootPos.X += NPC.velocity.X * 0.58f;
                    float relX = Math.Clamp((legs[i].FootPos.X - hipX) * moveSign, -22f, 22f);
                    legs[i].FootPos.X = hipX + relX * moveSign;
                    legs[i].FootPos.Y = MathHelper.Lerp(legs[i].FootPos.Y, FindGroundY(legs[i].FootPos.X, groundY), 0.5f);
                }
            }

            if (!anyStepping)
            {
                int next = WalkOrder[walkTurn];
                float hipX = restBody.X + (legs[next].IsHindLeg ? legs[next].HipOffset.X - 2f : legs[next].HipOffset.X) * dir;
                float targetX = hipX + walkHalfStride * moveSign;
                float lag = (targetX - legs[next].FootPos.X) * moveSign;
                if (lag >= 10f)
                {
                    legs[next].Stepping = true;
                    legs[next].StepProgress = 0f;
                    legs[next].StepStart = legs[next].FootPos;
                    legs[next].StepTarget = new Vector2(targetX, FindGroundY(targetX, groundY));
                    walkTurn = (walkTurn + 1) % 4;
                }
            }
        }

        for (int i = 0; i < 4; i++)
        {
            GetLimbLengths(legs[i].SpriteVariant, out float upperLen, out float lowerLen);
            Vector2 hip = bodyWorld + new Vector2(legs[i].HipOffset.X * dir, legs[i].HipOffset.Y).RotatedBy(bodyRotation);

            KineChain chain = legs[i].Chain;
            chain.limbs[0].Length = upperLen;
            chain.limbs[1].Length = lowerLen;
            chain.bendDirection = legs[i].IsHindLeg ? -dir : dir;
            chain.basePoint = hip;
            chain.GenUpdate(legs[i].FootPos);
        }
    }

    private Vector2 GetActionFootTarget(int i, int dir, Vector2 hip, float restFootX, float groundY)
    {
        switch (AI_State)
        {
            case ActionState.Cooking:
                if (i == 1)
                {
                    float paw = animTimer * 4.5f;
                    float pawLift = MathF.Max(0f, MathF.Sin(paw));
                    float pawSlide = MathF.Cos(paw);
                    return new Vector2(restFootX + (5.5f + pawSlide * 12.5f) * dir, groundY - pawLift * 15f);
                }
                float braceX = restFootX + (legs[i].IsHindLeg ? -5.5f : 4f) * dir;
                return new Vector2(braceX, FindGroundY(braceX, groundY));

            case ActionState.Dashing:
                float skidX = restFootX + (legs[i].IsHindLeg ? -11f : 16.5f) * dir;
                return new Vector2(skidX, FindGroundY(skidX, groundY));

            case ActionState.Leaping:
                if (NPC.velocity.Y < 0f)
                {
                    return i switch
                    {
                        0 => hip + new Vector2(30f * dir, 30f),
                        1 => hip + new Vector2(22f * dir, 34f),
                        _ => hip + new Vector2(-30f * dir, 35.5f)
                    };
                }
                return i switch
                {
                    0 => hip + new Vector2(22f * dir, 45f),
                    1 => hip + new Vector2(16.5f * dir, 45f),
                    _ => hip + new Vector2(-11f * dir, 41f)
                };

            case ActionState.Clawing:
                {
                    float clawT = 1f - StateTimer / 20f;
                    if (i == 1)
                    {
                        Vector2 high = hip + new Vector2(33f * dir, 5.5f);
                        Vector2 low = hip + new Vector2(13.5f * dir, 48f);
                        return Vector2.Lerp(high, low, MathHelper.SmoothStep(0f, 1f, clawT));
                    }
                    if (i == 0)
                    {
                        Vector2 high = hip + new Vector2(27.5f * dir, 19f);
                        Vector2 low = hip + new Vector2(16.5f * dir, 48f);
                        return Vector2.Lerp(high, low, MathHelper.SmoothStep(0f, 1f, clawT));
                    }
                    float hindX = restFootX - 8f * dir;
                    return new Vector2(hindX, FindGroundY(hindX, groundY));
                }

            case ActionState.Roaring:
                {
                    float roarT = 1f - StateTimer / 55f;
                    float env = MathF.Sin(roarT * MathHelper.Pi);
                    float roarX = restFootX + (legs[i].IsHindLeg ? -5.5f : 5.5f) * dir;
                    float lift = legs[i].IsHindLeg ? 0f : 5.5f * env;
                    return new Vector2(roarX, FindGroundY(roarX, groundY) - lift);
                }

            default:
                return new Vector2(restFootX, FindGroundY(restFootX, groundY));
        }
    }

    private void StateSwitch()
    {
        if (StandStill)
        {
            AI_State = ActionState.Idle;
            return;
        }

        switch (AI_State)
        {
            case ActionState.Chasing:
                AI_State = ActionState.Cooking;
                StateTimer = 35;
                break;
            case ActionState.Cooking:
                AttackCycle = ++AttackCycle % 4;
                NPC.TargetClosest(false);
                if (Main.player[NPC.target].dead)
                {
                    ValidTargets = false;
                    AttackCycle = 1;
                }
                switch (AttackCycle)
                {
                    case 0:
                        AI_State = ActionState.Dashing;
                        WrapCount = 0;
                        StateTimer = 115;
                        SoundEngine.PlaySound(SoundID.NPCDeath17, NPC.Center);
                        if (Math.Sign(Main.windSpeedCurrent) != NPC.direction)
                        {
                            Main.windSpeedCurrent *= -1f;
                            Main.windSpeedTarget *= -1f;
                        }
                        break;
                    case 1:
                        AI_State = ActionState.Roaring;
                        StateTimer = 55;
                        Main.LocalPlayer.GetITDPlayer().BetterScreenshake(20, 4, 4, false);
                        SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
                        break;
                    case 2:
                        AI_State = ActionState.Leaping;
                        NPC.noTileCollide = true;
                        StateTimer = 60;
                        Vector2 distance = Main.player[NPC.target].Center - NPC.Center;
                        distance.X /= StateTimer;
                        distance.Y = distance.Y / StateTimer - 0.18f * StateTimer;
                        JumpX = Math.Clamp(distance.X + Math.Sign(distance.X) * 2f, -16, 16);
                        JumpY = distance.Y;
                        for (int j = 0; j < 5; j++)
                        {
                            float offset = -NPC.width + (NPC.width * Main.rand.NextFloat(2f));
                            Vector2 position = NPC.Center + new Vector2(offset, NPC.height * 0.5f - 20f);
                            Gore.NewGorePerfect(NPC.GetSource_FromThis(), position, new Vector2(offset * 0.02f, Main.rand.NextFloat()), 61 + j % 3);
                        }
                        SoundEngine.PlaySound(SoundID.NPCDeath17, NPC.Center);
                        break;
                    case 3:
                        AI_State = ActionState.Clawing;
                        StateTimer = 20;
                        NPC.velocity.X = NPC.direction * 12f;
                        SoundEngine.PlaySound(SoundID.Item74, NPC.Center);
                        break;
                }
                break;
            default:
                AI_State = ActionState.Chasing;
                StateTimer = 90;
                break;
        }
    }

    private void SpikeAttack(int i)
    {
        Point point = NPC.Bottom.ToTileCoordinates();
        point.X += NPC.direction * 3;

        int num = point.X + i * NPC.direction;
        int bestY = SpikeAttackFindBestY(ref point, num);
        if (!WorldGen.ActiveAndWalkableTile(num, bestY))
        {
            return;
        }
        Vector2 position = new(num * 16 + 8, bestY * 16 - 8);
        Vector2 velocity = new Vector2(0f, -1f).RotatedBy((double)(i * NPC.direction * (0.7853982f / 20f)), default);
        Projectile.NewProjectile(NPC.GetSource_FromThis(), position, velocity, ModContent.ProjectileType<SandSpike>(), 15, 0f, -1, 0f, Main.rand.NextFloat(0.3f, 0.4f) + i * 0.9f / 20f, 0f);
    }

    private static int SpikeAttackFindBestY(ref Point sourceTileCoords, int x)
    {
        int num = sourceTileCoords.Y;
        int num8 = 0;
        while (num8 < 20 && num >= 10 && WorldGen.SolidTile(x, num, false))
        {
            num--;
            num8++;
        }
        int num9 = 0;
        while (num9 < 20 && num <= Main.maxTilesY - 10 && !WorldGen.ActiveAndWalkableTile(x, num))
        {
            num++;
            num9++;
        }
        return num;
    }

    public override bool? CanFallThroughPlatforms()
    {
        Player player = Main.player[NPC.target];
        return AI_State == ActionState.Chasing && StateTimer < 80 && player.position.Y > NPC.position.Y + NPC.height;
    }

    private void GetLegGeometry(int variant, SpriteEffects spriteEffect, int dir, out Vector2 upHipOrigin, out Vector2 restHipToKneeWorld, out Vector2 lowKneeOrigin)
    {
        Texture2D upTex = UpLegTex[variant].Value;
        Texture2D lowTex = LowLegTex[variant].Value;

        float upHipX;
        float upHipY;
        float restKneeOffsetX;
        float restKneeOffsetY;
        float lowKneeX;
        float lowKneeY;

        if (variant == 0)
        {
            upHipX = 0.67f * upTex.Width;
            upHipY = 0.12f * upTex.Height;
            restKneeOffsetX = 0f;
            restKneeOffsetY = 22f;

            lowKneeX = 0.65f * lowTex.Width;
            lowKneeY = 0.13f * lowTex.Height;
        }
        else if (variant == 1)
        {
            upHipX = 0.5f * upTex.Width;
            upHipY = 0.1f * upTex.Height;
            restKneeOffsetX = 0f;
            restKneeOffsetY = 26f;

            lowKneeX = 0.5f * lowTex.Width;
            lowKneeY = 0.15f * lowTex.Height;
        }
        else
        {
            upHipX = 0.38f * upTex.Width;
            upHipY = 0.1f * upTex.Height;
            restKneeOffsetX = -7.5f * dir;
            restKneeOffsetY = 27.5f;

            lowKneeX = 0.6f * lowTex.Width;
            lowKneeY = 0.15f * lowTex.Height;
        }

        if (spriteEffect == SpriteEffects.FlipHorizontally)
        {
            upHipX = upTex.Width - upHipX;
            lowKneeX = lowTex.Width - lowKneeX;
        }

        upHipOrigin = new Vector2(upHipX, upHipY);
        restHipToKneeWorld = new Vector2(restKneeOffsetX, restKneeOffsetY);
        lowKneeOrigin = new Vector2(lowKneeX, lowKneeY);
    }

    private void DrawSingleLeg(SpriteBatch spriteBatch, int legIndex, Vector2 legShift, Vector2 screenPos, Color baseColor, SpriteEffects spriteEffect, int dir)
    {
        int variant = legs[legIndex].SpriteVariant;
        Texture2D upTex = UpLegTex[variant]?.Value;
        Texture2D lowTex = LowLegTex[variant]?.Value;
        KineChain chain = legs[legIndex].Chain;
        if (upTex == null || lowTex == null || chain == null)
            return;

        GetLegGeometry(variant, spriteEffect, dir, out Vector2 upHipOrigin, out Vector2 restHipToKnee, out Vector2 lowKneeOrigin);

        Vector2 hip = chain.joints[0] + legShift;
        Vector2 knee = chain.joints[1] + legShift;
        Vector2 foot = chain.joints[2] + legShift;

        float upRot = hip.AngleTo(knee) - restHipToKnee.ToRotation();
        float lowRot = knee.AngleTo(foot) - MathHelper.PiOver2;
        Color finalColor = baseColor.MultiplyRGB(legs[legIndex].Tint);

        spriteBatch.Draw(lowTex, knee - screenPos, null, finalColor, lowRot, lowKneeOrigin, NPC.scale, spriteEffect, 0f);
        spriteBatch.Draw(upTex, hip - screenPos, null, finalColor, upRot, upHipOrigin, NPC.scale, spriteEffect, 0f);
    }

    private void DrawAssembledSandberus(SpriteBatch spriteBatch, Vector2 worldOffset, Vector2 screenPos, Color drawColor, SpriteEffects spriteEffect, int dir, bool drawLegs)
    {
        Vector2 bodyCenterWorld = GetRestBodyWorld(dir) + bodyOffset + worldOffset;

        if (drawLegs)
        {
            Vector2 legShift = bodyCenterWorld - lastBodyWorld;
            DrawSingleLeg(spriteBatch, 3, legShift, screenPos, drawColor, spriteEffect, dir);
            DrawSingleLeg(spriteBatch, 2, legShift, screenPos, drawColor, spriteEffect, dir);
            DrawSingleLeg(spriteBatch, 0, legShift, screenPos, drawColor, spriteEffect, dir);
            DrawSingleLeg(spriteBatch, 1, legShift, screenPos, drawColor, spriteEffect, dir);
        }

        Texture2D bodyTex = BodyTex?.Value ?? TextureAssets.Npc[Type].Value;
        if (bodyTex != null)
        {
            spriteBatch.Draw(
                bodyTex,
                bodyCenterWorld - screenPos,
                null,
                drawColor,
                bodyRotation,
                bodyTex.Size() * 0.5f,
                NPC.scale,
                spriteEffect,
                0f
            );
        }

        Texture2D head1Tex = Head1Tex?.Value;
        if (head1Tex != null)
        {
            Vector2 mount0 = new Vector2(
                (skulls[0].MountOffset.X + skulls[0].LocalOffset.X * dir) * dir,
                skulls[0].MountOffset.Y + skulls[0].LocalOffset.Y
            ).RotatedBy(bodyRotation);

            spriteBatch.Draw(
                head1Tex,
                bodyCenterWorld + mount0 - screenPos,
                null,
                drawColor,
                skulls[0].Rotation,
                head1Tex.Size() * 0.5f,
                NPC.scale,
                spriteEffect,
                0f
            );
        }

        Texture2D head2Tex = Head2Tex?.Value;
        if (head2Tex != null)
        {
            Vector2 mount1 = new Vector2(
                (skulls[1].MountOffset.X + skulls[1].LocalOffset.X * dir) * dir,
                skulls[1].MountOffset.Y + skulls[1].LocalOffset.Y
            ).RotatedBy(bodyRotation);

            spriteBatch.Draw(
                head2Tex,
                bodyCenterWorld + mount1 - screenPos,
                null,
                drawColor,
                skulls[1].Rotation,
                head2Tex.Size() * 0.5f,
                NPC.scale,
                spriteEffect,
                0f
            );
        }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (!rigInitialized)
            InitializeRig();

        int dir = FacingDir;
        SpriteEffects spriteEffect = dir == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        if (AI_State == ActionState.Dashing || AI_State == ActionState.Leaping)
        {
            for (int k = NPC.oldPos.Length - 1; k >= 0; k--)
            {
                if (NPC.oldPos[k] == Vector2.Zero)
                    continue;
                Vector2 trailOffset = NPC.oldPos[k] - NPC.position;
                Color trailColor = drawColor * ((NPC.oldPos.Length - k) / (float)(NPC.oldPos.Length + 2)) * 0.55f;
                DrawAssembledSandberus(spriteBatch, trailOffset, screenPos, trailColor, spriteEffect, dir, false);
            }
        }
        else if (AI_State == ActionState.Cooking || AI_State == ActionState.Roaring)
        {
            screenPos += new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-3f, 3f));
        }

        DrawAssembledSandberus(spriteBatch, Vector2.Zero, screenPos, drawColor, spriteEffect, dir, true);
        return false;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.MasterModeDropOnAllPlayers(ModContent.ItemType<BottomlessSandBucket>(), 1));
        LeadingConditionRule notExpertRule = new(new Conditions.NotExpert());
        notExpertRule.OnSuccess(ItemDropRule.Common(ModContent.ItemType<Skullmet>(), 1));
        notExpertRule.OnSuccess(ItemDropRule.Common(ModContent.ItemType<Dunebarrel>(), 5));
        notExpertRule.OnSuccess(ItemDropRule.Common(ItemID.SandBlock, 1, 20, 30));
        notExpertRule.OnSuccess(ItemDropRule.Common(ItemID.DesertFossil, 1, 5, 15));
        notExpertRule.OnSuccess(ItemDropRule.Common(ItemID.FossilOre, 1, 5, 8));
        npcLoot.Add(notExpertRule);
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<SandberusBag>()));
    }
}