namespace DanielFuzesi.Terrain.Material.Tests
{
    using DanielFuzesi.Terrain.Material.Editor;
    using NUnit.Framework;
    using UnityEngine;

    public class TerrainMaterialVerificationTests
    {
        [Test]
        public void SamplingHelpersMatchExpected()
        {
            if (!SystemInfo.supportsComputeShaders) Assert.Ignore("No compute support.");
            StringAssert.StartsWith("PASS: 18 GPU outputs", TerrainMaterialVerification.VerifySampling());
        }

        [Test, Timeout(900000)]
        public void UsedKeywordSetsCompile()
        {
            if (!SystemInfo.supportsComputeShaders) Assert.Ignore("No compute support.");
            string report = TerrainMaterialVerification.VerifyShaderVariants();
            StringAssert.StartsWith("PASS: 67 terrain shader variant compile requests", report);
            StringAssert.DoesNotContain("Warning:", report);
        }
    }
}
