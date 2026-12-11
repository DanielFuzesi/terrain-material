namespace DanielFuzesi.Terrain.Material.Samples
{
    using UnityEngine;

    /// <summary>
    /// The patch shape on the CPU, for the side walls and the camera. Mirrors patch_dryness, escarpment_edge,
    /// massif_base and patch_height in MaterialPatch.compute: keep both identical.
    /// </summary>
    public static class MaterialPatchShape
    {
        /// <summary>0 in the wet half, rising to 1 towards the dry near (-x, -z) corner.</summary>
        public static float Dryness(Vector2 p)
        {
            // Distance into the dry corner along the diagonal, with a wavy border so sand and grass interlock at patch scale.
            float d = -(p.x + p.y) + 38.0f * Mathf.Sin(p.x * 0.029f - p.y * 0.017f + 1.1f) + 22.0f * Mathf.Sin(p.y * 0.061f + p.x * 0.037f + 2.3f);
            return SmoothStep(0.10f, 0.45f, d / 512.0f);
        }

        /// <summary>
        /// Signed distance in metres across the escarpment line, positive on the high (+x) side. The line bends west
        /// until its sine reaches the trough (argument 3 pi / 2, z about 196 m) and then runs straight to the far edge;
        /// the sine has zero slope there, so capping its argument leaves no kink.
        /// </summary>
        public static float EscarpmentEdge(Vector2 p) => p.x - 25.0f - 36.0f * Mathf.Sin(Mathf.Min(p.y * 0.024f, 4.712389f));

        /// <summary>The massif's smooth dome in metres, before its crests (massif_base in the compute shader).</summary>
        public static float MassifBase(Vector2 p)
        {
            Vector2 m = (p - new Vector2(150.0f, 140.0f)) / 105.0f;
            return 135.0f * Mathf.Exp(-Vector2.Dot(m, m));
        }

        /// <summary>Height in metres; p in metres with the patch centred on the origin.</summary>
        public static float Height(Vector2 p)
        {
            float dry = Dryness(p);
            // Rolling hills over the whole patch, lower in the dry corner so hills and dunes together stay below the
            // slope rock angle.
            float hills = (1.0f - 0.6f * dry) * (12.0f * Mathf.Sin(p.x * 0.021f + 0.4f) * Mathf.Cos(p.y * 0.017f - 0.7f) + 4.0f * Mathf.Sin((p.x + p.y) * 0.033f));
            // An escarpment: the ground steps up 24 m towards +x along a winding line near x = 25 m. Its bends turn
            // parts of the face towards the staging sun and parts away from it, so the face shows light and shade.
            float escarpment = 24.0f * SmoothStep(-9.0f, 9.0f, EscarpmentEdge(p));
            // A massif with rounded crests in the far (+x, +z) corner. A smooth |sin| (radius 0.15) keeps the ridges
            // free of creases, and the crest height ramps in with SmoothStep, not a clamp, so it has no kink.
            float massif = MassifBase(p);
            float s = Mathf.Sin(p.x * 0.047f + 1.3f * Mathf.Sin(p.y * 0.021f));
            float crest = 1.0f - (Mathf.Sqrt(s * s + 0.0225f) - 0.15f) / (Mathf.Sqrt(1.0225f) - 0.15f);
            massif += 26.0f * crest * SmoothStep(20.0f, 90.0f, massif);
            // Dunes in the dry near (-x, -z) corner. Their ridges run across the staging sun's compass direction
            // (-0.766, 0.643), so one flank faces the sun and the other lies in shade.
            float dunes = dry * 3.0f * (Mathf.Sin(0.12f * (-0.766f * p.x + 0.643f * p.y) + 0.6f * Mathf.Sin((0.643f * p.x + 0.766f * p.y) * 0.023f)) + 1.0f);
            return 30.0f + hills + escarpment + massif + dunes;
        }

        // HLSL smoothstep (Mathf.SmoothStep is a different function).
        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3.0f - 2.0f * t);
        }
    }
}
