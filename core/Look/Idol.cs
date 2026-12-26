using System.Numerics;
using SecretGame.Core.Figure;

namespace SecretGame.Core.Look;

/// <summary>
/// The shape of a figure of ours: long, plain and closed, broad above and pointed below, like something small that was made to hang from a line. Where a
/// head would be it has the ring that the line went through.
/// </summary>
public static class Idol
{
    /// <summary>The size of its smallest details, in metres. A corner of its mesh lies on every so many of them.</summary>
    public const float Cell = 0.0115f;

    public static Solid Shape(Build build)
    {
        Pose rest = build.Rest();
        Vector3 J(Joint j) => rest.Joints[(int)j];
        Vector3 pelvis = J(Joint.Pelvis), waist = J(Joint.Waist), neck = J(Joint.Neck), head = J(Joint.Head), crown = J(Joint.Crown);
        Vector3 Up(Vector3 at, float by) => at + new Vector3(0f, by, 0f);
        float s = build.Stout;
        var solid = new Solid();

        // The legs come first, so that the trunk flows into both of them and they do not flow into each other.
        for (int side = 0; side < 2; side++)
            solid.Cone((int)Bone.ThighL + side, Up(J(Joint.HipL + side), 0.01f), J(Joint.KneeL + side), 0.053f * s, 0.041f * s, side == 0 ? 0f : 0.010f, new Vector3(0.98f, 1f, 1.04f));
        solid.Apart((int)Bone.ThighL, (int)Bone.ThighR, (int)Bone.Pelvis);

        // Broad at the shoulders, and from there down ever narrower, to the points that it stands on.
        solid.Cone((int)Bone.Pelvis, Up(pelvis, -0.045f), Up(waist, -0.01f), 0.080f * s, 0.074f * s, 0.095f, new Vector3(1.16f, 1f, 0.90f));
        solid.Cone((int)Bone.Chest, waist, Up(neck, -0.125f), 0.074f * s, 0.116f * s, 0.05f, new Vector3(1.26f, 1f, 0.76f));
        solid.Cone((int)Bone.Chest, Up(neck, -0.11f), Up(neck, -0.02f), 0.075f * s, 0.043f * s, 0.07f, new Vector3(1.25f, 1f, 0.9f));
        solid.Cone((int)Bone.Neck, Up(neck, -0.05f), Up(head, 0.012f), 0.041f * s, 0.028f * s, 0.045f);

        // Instead of a head there is an eye, as on anything that is made to hang from a line.
        Vector3 tall = crown - head;
        float high = tall.Length() * 0.5f, thick = 0.026f;
        solid.Ring((int)Bone.Head, head + tall * 0.5f, 0.098f, high - thick, thick, 1.15f, 0.03f, MathF.Atan2(tall.Z, tall.Y));

        for (int side = 0; side < 2; side++)
        {
            Joint Of(Joint left) => left + side;
            Bone Is(Bone left) => left + side;
            float x = side == 0 ? 1f : -1f;
            Vector3 shoulder = J(Of(Joint.ShoulderL)), elbow = J(Of(Joint.ElbowL)), wrist = J(Of(Joint.WristL)), fingers = J(Of(Joint.FingersL));
            Vector3 knee = J(Of(Joint.KneeL)), ankle = J(Of(Joint.AnkleL)), toe = J(Of(Joint.ToeL));
            solid.Cone((int)Bone.Chest, new Vector3(0f, shoulder.Y + 0.005f, shoulder.Z), shoulder - new Vector3(x * 0.02f, 0.01f, 0f), 0.062f * s, 0.050f * s, 0.05f);
            solid.Cone((int)Is(Bone.ArmL), shoulder, elbow, 0.045f * s, 0.032f * s, 0.030f);
            solid.Cone((int)Is(Bone.ForearmL), elbow, wrist, 0.034f * s, 0.019f * s, 0.012f);
            solid.Cone((int)Is(Bone.HandL), wrist, fingers, 0.019f * s, 0.007f, 0.012f, new Vector3(0.75f, 1f, 1.35f));
            solid.Cone((int)Is(Bone.ShinL), knee, ankle, 0.044f * s, 0.022f * s, 0.012f);
            solid.Ball((int)Is(Bone.ShinL), Vector3.Lerp(knee, ankle, 0.32f) + new Vector3(0f, 0f, -0.014f), new Vector3(0.041f, 0.125f, 0.044f) * s, 0.02f);
            solid.Cone((int)Is(Bone.FootL), ankle, toe, 0.024f * s, 0.007f, 0.012f);
        }
        return solid;
    }
}
