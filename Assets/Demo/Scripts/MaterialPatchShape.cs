namespace DanielFuzesi.Terrain.Material.Samples
{
    using UnityEngine;

    /// <summary>
    /// The patch shape on the CPU, for the side walls and the camera. Mirrors patch_dryness and patch_height in
    /// MaterialPatch.compute: keep both identical.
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

        /// <summary>Height in metres; p in metres with the patch centred on the origin.</summary>
        public static float Height(Vector2 p)
        {
            // Rolling hills over the whole patch.
            float hills = 7.0f * Mathf.Sin(p.x * 0.021f + 0.4f) * Mathf.Cos(p.y * 0.017f - 0.7f) + 4.0f * Mathf.Sin((p.x + p.y) * 0.033f);
            // An escarpment: the ground steps up 24 m towards +x along a wavy line near x = 25 m.
            float edge = p.x - 25.0f - 14.0f * Mathf.Sin(p.y * 0.024f);
            float escarpment = 24.0f * SmoothStep(-9.0f, 9.0f, edge);
            // A massif with rounded crests in the far (+x, +z) corner. A smooth |sin| (radius 0.15) keeps the ridges
            // free of creases, and the crest height ramps in with SmoothStep, not a clamp, so it has no kink.
            Vector2 m = (p - new Vector2(150.0f, 140.0f)) / 105.0f;
            float massif = 135.0f * Mathf.Exp(-Vector2.Dot(m, m));
            float s = Mathf.Sin(p.x * 0.047f + 1.3f * Mathf.Sin(p.y * 0.021f));
            float crest = 1.0f - (Mathf.Sqrt(s * s + 0.0225f) - 0.15f) / (Mathf.Sqrt(1.0225f) - 0.15f);
            massif += 26.0f * crest * SmoothStep(0.0f, 90.0f, massif);
            // Dunes in the dry near (-x, -z) corner.
            float dunes = Dryness(p) * 3.0f * (Mathf.Sin(p.x * 0.11f + p.y * 0.05f + 0.6f * Mathf.Sin(p.y * 0.023f)) + 1.0f);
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
