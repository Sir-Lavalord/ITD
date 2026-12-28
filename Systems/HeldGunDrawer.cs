using System;
using System.Collections.Generic;
using Terraria.DataStructures;
using Terraria.GameContent;

namespace ITD.Systems;

public sealed class FrontGunLayer : PlayerDrawLayer
{
	// DrawLayerData is from GlowmaskData
	private static Dictionary<int, DrawLayerData> ItemLayerData { get; set; }
	
    public static void RegisterData(int type, DrawLayerData data = null)
    {
		if (data == null)
			data = new DrawLayerData();
		ItemLayerData.TryAdd(type, data);
    }

    public override void Load()
    {
        ItemLayerData = [];
    }

    public override void Unload()
    {
        ItemLayerData = null;
    }

    public override Position GetDefaultPosition()
    {
        return new AfterParent(PlayerDrawLayers.HeldItem);
    }

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player drawPlayer = drawInfo.drawPlayer;
        Item heldItem = drawInfo.heldItem;

        if (drawInfo.shadow != 0f || drawPlayer.JustDroppedAnItem || drawPlayer.frozen || drawPlayer.pulley || !drawPlayer.CanVisuallyHoldItem(heldItem) || heldItem.type <= ItemID.None || drawPlayer.dead || drawPlayer.wet && heldItem.noWet)
        {
            return false;
        }

        return true;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player drawPlayer = drawInfo.drawPlayer;
        ITDPlayer modPlayer = drawPlayer.GetModPlayer<ITDPlayer>();

        Item heldItem = drawInfo.heldItem;
		
		DrawLayerData data = null;
        foreach (var pair in ItemLayerData)
        {
            var key = pair.Key;
            var value = pair.Value;
            if (key == heldItem.type)
            {
				data = value;
            }
        }

        if (data == null)
        {
            return;
        }

        Texture2D texture = TextureAssets.Item[heldItem.type].Value;
        Rectangle sourceRectangle = texture.Frame(1, 1);
		

        Color drawColor = Lighting.GetColor((int)(drawInfo.Position.X + drawPlayer.width * 0.5) / 16, (int)((drawInfo.Position.Y + drawPlayer.height * 0.5) / 16.0));

        Vector2 position = new Vector2((int)(drawInfo.Position.X - drawPlayer.bodyFrame.Width / 2 + drawPlayer.width / 2), (int)(drawInfo.Position.Y + drawPlayer.height - drawPlayer.bodyFrame.Height + 4f)) + drawPlayer.bodyPosition + new Vector2(drawPlayer.bodyFrame.Width / 2, drawPlayer.bodyFrame.Height / 2) - new Vector2(drawPlayer.direction * 5f, 0f);//Player.MountedCenter - new Vector2(Player.direction*4f, Player.gravDir*2f);
        position -= Main.screenPosition;

        Vector2 offset0 = Main.OffsetsPlayerHeadgear[drawPlayer.bodyFrame.Y / drawPlayer.bodyFrame.Height];
        offset0.Y -= 2f;
        position += offset0 * drawPlayer.gravDir;

        if (drawInfo.compFrontArmFrame.X / drawInfo.compFrontArmFrame.Width >= 7)
        {
            position += new Vector2(drawPlayer.direction, drawPlayer.gravDir);
        }

        float rotation = (Vector2.Normalize(modPlayer.MousePosition - drawPlayer.MountedCenter) * drawPlayer.direction).ToRotation();

        Vector2 origin = new(0f, texture.Height);
        SpriteEffects effects = SpriteEffects.None;
        if (drawPlayer.direction == -1)
        {
            origin += new Vector2(texture.Width, 0f);
            effects = SpriteEffects.FlipHorizontally;
        }
        if (drawPlayer.gravDir == -1)
        {
            origin -= new Vector2(0f, texture.Height);
            effects |= SpriteEffects.FlipVertically;
        }

        float adjustedItemScale = drawPlayer.GetAdjustedItemScale(heldItem);
        Vector2 offset1 = heldItem.ModItem.HoldoutOffset() ?? new Vector2();

        DrawData drawData0 = new(texture, position, sourceRectangle, drawColor, rotation - modPlayer.recoilFront * drawPlayer.direction * drawPlayer.gravDir, origin + new Vector2((offset1.X - 4f) * drawPlayer.direction, (offset1.Y - 4f) * drawPlayer.gravDir), adjustedItemScale, effects, 0f);
        drawInfo.DrawDataCache.Add(drawData0);
		
		if (data.Texture != null)
		{
			Texture2D glow = data.Texture.Value;
			DrawData drawData1 = new(glow, position, sourceRectangle, data.Color(), rotation - modPlayer.recoilFront * drawPlayer.direction * drawPlayer.gravDir, origin + new Vector2((offset1.X - 4f) * drawPlayer.direction, (offset1.Y - 4f) * drawPlayer.gravDir), adjustedItemScale, effects, 0f);
			drawInfo.DrawDataCache.Add(drawData1);
		}
    }
}

public sealed class BackGunLayer : PlayerDrawLayer
{
    // DrawLayerData is from GlowmaskData
	private static Dictionary<int, DrawLayerData> ItemLayerData { get; set; }
	
    public static void RegisterData(int type, DrawLayerData data = null)
    {
		if (data == null)
			data = new DrawLayerData();
		ItemLayerData.TryAdd(type, data);
    }

    public override void Load()
    {
        ItemLayerData = [];
    }

    public override void Unload()
    {
        ItemLayerData = null;
    }

    public override Position GetDefaultPosition()
    {
        return new AfterParent(PlayerDrawLayers.Skin);
    }

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player drawPlayer = drawInfo.drawPlayer;
        Item heldItem = drawInfo.heldItem;

        if (drawInfo.shadow != 0f || drawPlayer.JustDroppedAnItem || drawPlayer.frozen || drawPlayer.pulley || !drawPlayer.CanVisuallyHoldItem(heldItem) || heldItem.type <= ItemID.None || drawPlayer.dead || drawPlayer.wet && heldItem.noWet)
        {
            return false;
        }

        return true;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player drawPlayer = drawInfo.drawPlayer;
        ITDPlayer modPlayer = drawPlayer.GetModPlayer<ITDPlayer>();

        Item heldItem = drawInfo.heldItem;

        DrawLayerData data = null;
        foreach (var pair in ItemLayerData)
        {
            var key = pair.Key;
            var value = pair.Value;
            if (key == heldItem.type)
            {
				data = value;
            }
        }

        if (data == null)
        {
            return;
        }

        Texture2D texture = TextureAssets.Item[heldItem.type].Value;
        Rectangle sourceRectangle = texture.Frame(1, 1);

        Color drawColor = Lighting.GetColor((int)(drawInfo.Position.X + drawPlayer.width * 0.5) / 16, (int)((drawInfo.Position.Y + drawPlayer.height * 0.5) / 16.0));

        Vector2 position = new Vector2((int)(drawInfo.Position.X - drawPlayer.bodyFrame.Width / 2 + drawPlayer.width / 2), (int)(drawInfo.Position.Y + drawPlayer.height - drawPlayer.bodyFrame.Height + 4f)) + drawPlayer.bodyPosition + new Vector2(drawPlayer.bodyFrame.Width / 2, drawPlayer.bodyFrame.Height / 2) + new Vector2(drawPlayer.direction * 6f, drawPlayer.gravDir * 2f);//Player.MountedCenter - new Vector2(Player.direction*4f, Player.gravDir*2f);
        position -= Main.screenPosition;

        Vector2 offset0 = Main.OffsetsPlayerHeadgear[drawPlayer.bodyFrame.Y / drawPlayer.bodyFrame.Height];
        offset0.Y -= 2f;
        position += offset0 * drawPlayer.gravDir;

        if (drawInfo.compFrontArmFrame.X / drawInfo.compFrontArmFrame.Width >= 7)
        {
            position += new Vector2(drawPlayer.direction, drawPlayer.gravDir);
        }

        float rotation = (Vector2.Normalize(modPlayer.MousePosition - drawPlayer.MountedCenter) * drawPlayer.direction).ToRotation();

        Vector2 origin = new(0f, texture.Height);
        SpriteEffects effects = SpriteEffects.None;
        if (drawPlayer.direction == -1)
        {
            origin += new Vector2(texture.Width, 0f);
            effects = SpriteEffects.FlipHorizontally;
        }
        if (drawPlayer.gravDir == -1)
        {
            origin -= new Vector2(0f, texture.Height);
            effects |= SpriteEffects.FlipVertically;
        }

        float adjustedItemScale = drawPlayer.GetAdjustedItemScale(heldItem);
        Vector2 offset1 = heldItem.ModItem.HoldoutOffset() ?? new Vector2();

        DrawData drawData = new(texture, position, sourceRectangle, drawColor, rotation - modPlayer.recoilBack * drawPlayer.direction * drawPlayer.gravDir, origin + new Vector2(offset1.X * drawPlayer.direction, offset1.Y * drawPlayer.gravDir), adjustedItemScale, effects, 0f);
        drawInfo.DrawDataCache.Add(drawData);
		
		if (data.Texture != null)
		{
			Texture2D glow = data.Texture.Value;
			DrawData drawData1 = new(glow, position, sourceRectangle, data.Color(), rotation - modPlayer.recoilFront * drawPlayer.direction * drawPlayer.gravDir, origin + new Vector2((offset1.X - 4f) * drawPlayer.direction, (offset1.Y - 4f) * drawPlayer.gravDir), adjustedItemScale, effects, 0f);
			drawInfo.DrawDataCache.Add(drawData1);
		}
    }
}