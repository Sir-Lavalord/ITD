using System;

namespace ITD.Kinematics;

public struct KineLimb(float length, Func<float> minAngle = null, Func<float> maxAngle = null)
{
    public float Length { get; set; } = length;
    public Func<float> MinAngle { get; set; } = minAngle ?? (() => -MathF.Tau);
    public Func<float> MaxAngle { get; set; } = maxAngle ?? (() => MathF.Tau);
    public static void Draw(Vector2[] joints, int i, SpriteBatch spriteBatch, Vector2 screenPos, Color color, Texture2D tex, bool shouldBeMirrored)
    {
        Vector2 a = joints[i];
        Vector2 b = joints[i + 1];
        Point tileCoords = Vector2.Lerp(a, b, 0.5f).ToTileCoordinates();
        spriteBatch.Draw(tex, a - screenPos, null, Lighting.GetColor(tileCoords.X, tileCoords.Y).MultiplyRGB(color), a.AngleTo(b), new Vector2(0f, tex.Height / 2f), 1f, shouldBeMirrored ? SpriteEffects.FlipVertically : SpriteEffects.None, default);
    }
}
public class KineChain
{
    public const float BIAS = 3f;
    public const int ITERATIONS = 32;
    public Vector2 basePoint { get; set; }
    public float rootAngle { get; set; }
    public int bendDirection { get; set; }
    public KineLimb[] limbs;
    public Vector2[] joints;
    float limbsLength
    {
        get
        {
            float add = 0;
            for (int i = 0; i < limbs.Length; i++)
            {
                add += limbs[i].Length;
            }
            return add;
        }
    }
    public KineChain(float x, float y, params KineLimb[] limbsP)
    {
        basePoint = new Vector2(x, y);
        limbs = [.. limbsP];
        joints = new Vector2[limbs.Length + 1];
        joints[0] = basePoint;
        for (int i = 0; i < limbs.Length; i++)
        {
            joints[i + 1] = joints[i] + new Vector2(limbs[i].Length, 0);
        }
    }
    public void Shift(Vector2 offset)
    {
        basePoint += offset;
        for (int i = 0; i < joints.Length; i++)
        {
            joints[i] += offset;
        }
    }
    public void GenUpdate(Vector2 target)
    {
        if (limbs.Length == 2)
        {
            SolveTwoBoneIK(target);
            return;
        }

        Vector2[] jointsP = [.. joints];
        var dist = UpdateIK(target);
        if (dist > BIAS * BIAS)
        {
            Vector2[] bestJoints = [.. joints];
            joints = jointsP;
            float fallbackDist = UpdateIK(basePoint + (target - basePoint).SafeNormalize(Vector2.Zero) * basePoint.Distance(joints[limbs.Length]));
            if (fallbackDist > dist)
            {
                joints = bestJoints;
            }
        }
    }
    public float SolveTwoBoneIK(Vector2 target)
    {
        float l1 = limbs[0].Length;
        float l2 = limbs[1].Length;
        Vector2 toTarget = target - basePoint;
        float dist = toTarget.Length();
        float targetAngle = dist > 0.0001f ? toTarget.ToRotation() : rootAngle;

        float minReach = MathF.Abs(l1 - l2) + 0.01f;
        float maxReach = l1 + l2 - 0.01f;
        float clampedDist = MathHelper.Clamp(dist, minReach, maxReach);

        float cosAlpha = MathHelper.Clamp((l1 * l1 + clampedDist * clampedDist - l2 * l2) / (2f * l1 * clampedDist), -1f, 1f);
        float cosGamma = MathHelper.Clamp((l1 * l1 + l2 * l2 - clampedDist * clampedDist) / (2f * l1 * l2), -1f, 1f);
        float alpha = MathF.Acos(cosAlpha);
        float beta = MathF.PI - MathF.Acos(cosGamma);

        int bend = bendDirection;
        if (bend == 0)
        {
            Vector2 kneeA = basePoint + new Vector2(l1, 0f).RotatedBy(targetAngle - alpha);
            Vector2 kneeB = basePoint + new Vector2(l1, 0f).RotatedBy(targetAngle + alpha);
            bend = kneeA.DistanceSQ(joints[1]) <= kneeB.DistanceSQ(joints[1]) ? 1 : -1;
        }

        float upperAngle = targetAngle - bend * alpha;
        float rawUpperDiff = MathHelper.WrapAngle(upperAngle - rootAngle);
        float upperDiff = MathHelper.Clamp(rawUpperDiff, limbs[0].MinAngle(), limbs[0].MaxAngle());
        float finalUpper = rootAngle + upperDiff;

        joints[0] = basePoint;
        joints[1] = joints[0] + new Vector2(l1, 0f).RotatedBy(finalUpper);

        float rawLowerDiff = MathF.Abs(upperDiff - rawUpperDiff) > 0.001f
            ? MathHelper.WrapAngle(joints[1].AngleTo(target) - finalUpper)
            : bend * beta;
        float lowerDiff = MathHelper.Clamp(rawLowerDiff, limbs[1].MinAngle(), limbs[1].MaxAngle());
        float finalLower = finalUpper + lowerDiff;

        joints[2] = joints[1] + new Vector2(l2, 0f).RotatedBy(finalLower);
        return joints[2].DistanceSQ(target);
    }
    public float UpdateIK(Vector2 target)
    {
        if (limbs.Length == 2)
        {
            return SolveTwoBoneIK(target);
        }

        var dist = basePoint.DistanceSQ(target);
        var iterations = 0;

        if (dist > limbsLength * limbsLength)
        {
            float angle = basePoint.AngleTo(target);
            joints[0] = basePoint;
            for (int i = 0; i < limbs.Length; i++)
            {
                joints[i + 1] = joints[i] + new Vector2(limbs[i].Length, 0).RotatedBy(angle);
            }
            ForwardPass();
            return 0f;
        }
        var minDist = float.PositiveInfinity;
        Vector2[] minJoints = [.. joints];
        while (iterations < ITERATIONS)
        {
            BackwardPass(target);
            ForwardPass();
            iterations++;
            dist = joints[limbs.Length].DistanceSQ(target);
            if (minDist > dist)
            {
                minDist = dist;
                minJoints = [.. joints];
            }
            if (dist <= 0.01f)
            {
                break;
            }
        }
        if (dist > minDist)
        {
            joints = minJoints;
        }
        return joints[limbs.Length].DistanceSQ(target);
    }
    public void BackwardPass(Vector2 target)
    {
        joints[limbs.Length] = target;
        for (int i = limbs.Length; i > 0; i--)
        {
            var limb = limbs[i - 1];
            var a = joints[i];
            var b = joints[i - 1];
            var curRootAngle = i > 1 ? joints[i - 2].AngleTo(b) : rootAngle;
            var rawDiffAngle = MathHelper.WrapAngle(b.AngleTo(a) - curRootAngle);
            var diffAngle = MathHelper.Clamp(rawDiffAngle, limb.MinAngle(), limb.MaxAngle());
            var angle = curRootAngle + diffAngle;
            joints[i - 1] = a + new Vector2(limb.Length, 0).RotatedBy(angle + MathF.PI);
        }
    }
    public void ForwardPass()
    {
        var curRootAngle = rootAngle;
        joints[0] = basePoint;
        for (int i = 0; i < limbs.Length; i++)
        {
            var limb = limbs[i];
            var a = joints[i];
            var b = joints[i + 1];
            var rawDiffAngle = MathHelper.WrapAngle(a.AngleTo(b) - curRootAngle);
            var diffAngle = MathHelper.Clamp(rawDiffAngle, limb.MinAngle(), limb.MaxAngle());
            var angle = curRootAngle + diffAngle;

            joints[i + 1] = a + new Vector2(limb.Length, 0).RotatedBy(angle);
            curRootAngle = angle;
        }
    }
    public void Draw(SpriteBatch spriteBatch, Vector2 screenPos, Color color, bool shouldBeMirrored, Texture2D texture, Texture2D startTexture = null, Texture2D endTexture = null)
    {
        for (int i = limbs.Length - 1; i >= 0; i--)
        {
            Texture2D textureToDraw = i == limbs.Length - 1 && startTexture != null ? startTexture : i == 0 && endTexture != null ? endTexture : texture;
            KineLimb.Draw(joints, i, spriteBatch, screenPos, color, textureToDraw, shouldBeMirrored);
        }
    }
}