using ITD.Content.Projectiles.Friendly.Melee;
using ITD.Utilities;
using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static System.Net.Mime.MediaTypeNames;

namespace ITD.Content.Items.Weapons.Melee;

public class Macuahuitl : ModItem
{
    public override void SetDefaults()
    {
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useAnimation = 30;
        Item.useTime = 30;
        Item.damage = 30;
        Item.knockBack = 4.5f;
        Item.width = 56;
        Item.height = 56;
        Item.scale = 1f;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.buyPrice(gold: 23);
        Item.DamageType = DamageClass.Melee;
        Item.shoot = ModContent.ProjectileType<MacuahuitlSwing>();
        Item.noMelee = true;
        Item.shootsEveryUse = true;
        Item.autoReuse = true;
    }
    public override void HoldItem(Player player)
    {
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
    {
        return false;
    }

    public override void UseStyle(Player player, Rectangle heldItemFrame)
    {
        float ChargeEnd = 0.65f;
        float SlamEnd = 0.80f;

        float progress = 1f - (float)player.itemAnimation / player.itemAnimationMax;
        float angle = GetSwingAngle(progress);
        var stretch = progress < ChargeEnd && progress > ChargeEnd * 0.4f
            ? Player.CompositeArmStretchAmount.ThreeQuarters
            : Player.CompositeArmStretchAmount.Full;

        int slamTick = Math.Max(1, (int)(player.itemAnimationMax * (1f - ChargeEnd)));
        if (player.itemAnimation == slamTick)
        {
            SoundEngine.PlaySound(SoundID.Item1, player.Center);
            SoundEngine.PlaySound(SoundID.Item39, player.Center);
            var who = player.GetITDPlayer();
            if (player.whoAmI == Main.myPlayer)
            {
                float rangeScale = player.GetAdjustedItemScale(Item) * (1.1f - who.macuaSwingStack * 0.075f);
                float swingDuration = Math.Max(30f, player.itemAnimationMax * (SlamEnd - ChargeEnd) * 8f);
                Projectile.NewProjectile(
                    player.GetSource_ItemUse(Item),
                    player.MountedCenter,
                    new Vector2(player.direction, 0f),
                    Item.shoot,
                    player.GetWeaponDamage(Item) * (int)(1f + who.macuaSwingStack * 0.15f),
                    player.GetWeaponKnockback(Item),
                    player.whoAmI,
                    player.direction * player.gravDir,
                    swingDuration,
                    rangeScale);
                NetMessage.SendData(MessageID.PlayerControls, -1, -1, null, player.whoAmI);
            }
        }

        float armRotation = (angle - MathHelper.PiOver2) * player.direction;
        player.SetCompositeArmFront(true, stretch, armRotation);
        player.itemLocation = player.GetFrontHandPosition(stretch, armRotation);
        player.itemRotation = (angle + MathHelper.PiOver4) * player.direction * player.gravDir;
    }

    private static float GetSwingAngle(float progress)
    {
        float ChargeEnd = 0.65f;
        float SlamEnd = 0.80f;

        float StartAngle = MathHelper.ToRadians(30);
        float ShoulderAngle = -MathHelper.ToRadians(150);
        float SlamAngle = 1.20f;
        float FollowThroughAngle = 1.30f;

        if (progress < ChargeEnd)
        {
            float t = progress / ChargeEnd;
            return MathHelper.Lerp(StartAngle, ShoulderAngle, 1f - MathF.Pow(1f - t, 3f));
        }

        if (progress < SlamEnd)
        {
            float t = (progress - ChargeEnd) / (SlamEnd - ChargeEnd);
            return MathHelper.Lerp(ShoulderAngle, SlamAngle, t * t);
        }

        float followT = (progress - SlamEnd) / (1f - SlamEnd);
        return MathHelper.Lerp(SlamAngle, FollowThroughAngle, 1f - (1f - followT) * (1f - followT));
    }
}