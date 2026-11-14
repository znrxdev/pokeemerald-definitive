using System.Security.Cryptography;
using System.Text;
using Xunit;
using static Emerald.Application.SourceEvolutionPresentation105;

namespace Emerald.Application.Tests;

public sealed class SourceEvolutionPresentation105Tests
{
    private static readonly IReadOnlyList<SprayParticle> NoSpray = Array.Empty<SprayParticle>();

    [Fact]
    public void EveryAffineCallbackMatchesTheIndependent407RowSourceOracle()
    {
        var rows = Enumerable.Range(0, AffineLastCall + 1).Select(local =>
        {
            var frame = CycleAt(local);
            return string.Join(",", local, frame.Callback, frame.Next, frame.PreScale, frame.PostScale,
                frame.ScaleSpeed, Boolean(frame.ShowingPost), frame.PreMatrix, frame.PostMatrix,
                Boolean(frame.AffineEnabled), Boolean(frame.PreVisible), Boolean(frame.PostVisible));
        });
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", rows)));
        // SHA256 of the original R105-EARLY-EVOLUTION-CONTRACT.json 407 callback rows.
        Assert.Equal("cca41327697ca22a36b56d38292053f4a4aa6bb60e02af4cd68561e89ff25867",
            Convert.ToHexString(digest).ToLowerInvariant());
    }

    [Fact]
    public void OamObservesTheTaskChangesOnTheFollowingCallback()
    {
        var launch = At(AffineStart, NoSpray);
        Assert.True(launch.Pre.Visible);
        Assert.False(launch.Post.Visible);

        var init = At(AffineStart + 1, NoSpray);
        Assert.True(init.Pre.AffineEnabled);
        Assert.True(init.Post.Visible);
        Assert.Equal(4096, init.Post.PA);
        Assert.Equal((0, 32), init.Post.SourcePixel(-2, 0));
        Assert.Equal((64, 32), init.Post.SourcePixel(2, 0));

        var firstResize = At(AffineStart + 3, NoSpray);
        Assert.Equal(266, firstResize.Pre.PA);
        Assert.Equal(2520, firstResize.Post.PA);

        var lastCycleOam = At(668, NoSpray);
        Assert.True(lastCycleOam.Pre.Visible);
        Assert.True(lastCycleOam.Post.AffineEnabled);
        Assert.Equal(4096, lastCycleOam.Post.PA);

        var nativePost = At(669, NoSpray);
        Assert.False(nativePost.Pre.Visible);
        Assert.True(nativePost.Post.Visible);
        Assert.False(nativePost.Post.AffineEnabled);
        Assert.Equal(256, nativePost.Post.PA);
        Assert.Equal((63, 63), nativePost.Post.SourcePixel(31, 31));
        Assert.Equal(FrontX, nativePost.Post.X);
        Assert.Equal(FrontY, nativePost.Post.Y);
    }

    [Theory]
    [InlineData(262, true, false, true, false)]
    [InlineData(263, true, false, true, true)]
    [InlineData(668, true, false, true, true)]
    [InlineData(669, true, false, true, false)]
    [InlineData(671, true, false, true, false)]
    [InlineData(263, true, true, true, false)]
    [InlineData(263, false, false, true, false)]
    [InlineData(263, true, false, false, false)]
    public void HeldBEqualityAndActiveTaskConstrainCancellation(
        int tick, bool bHeld, bool otherKeyHeld, bool canStop, bool accepted) =>
        Assert.Equal(accepted, CanCancel(tick, bHeld, otherKeyHeld, canStop));

    [Theory]
    [InlineData(263, 263, 264, 286)]
    [InlineData(264, 265, 266, 288)]
    [InlineData(667, 668, 669, 691)]
    [InlineData(668, 668, 669, 691)]
    public void CancellationRestoresThePreviousSpriteAtTheSourceCallbackBoundary(
        int accepted, int end, int fade, int cry)
    {
        Assert.Equal(new CancellationFrame(accepted, end, fade, cry), CancellationAt(accepted));

        var pending = At(end, NoSpray, accepted);
        Assert.True(pending.Post.Visible);
        Assert.True(pending.Pre.AffineEnabled);
        Assert.Equal(0, pending.PlainWhiteCoefficient);
        Assert.Equal(16, pending.PlainBlackCoefficient);

        var restored = At(end + 1, NoSpray, accepted);
        Assert.True(restored.Pre.Visible);
        Assert.False(restored.Pre.AffineEnabled);
        Assert.False(restored.Post.Visible);
        Assert.Equal(16, restored.Pre.WhiteCoefficient);
        Assert.False(restored.Background.Visible);
        Assert.Equal(Stage.CancelFade, restored.Phase);

        var ready = At(cry, NoSpray, accepted);
        Assert.Equal(Stage.ReadyForPreCry, ready.Phase);
        Assert.Equal(0, ready.Pre.WhiteCoefficient);
        Assert.Equal(0, ready.PlainWhiteCoefficient);
        Assert.Empty(ready.Particles);
    }

    [Theory]
    [InlineData(0, 22)]
    [InlineData(4, 54)]
    [InlineData(10, 102)]
    [InlineData(16, 150)]
    public void PaletteFadeKeepsTheTwoPassCadenceAndFiveFinishingCallbacks(int delay, int end)
    {
        Assert.Equal(end, FadeEndAge(delay));
        Assert.Equal(0, FadeCoefficientAt(0, delay, 0, 16));
        Assert.Equal(0, FadeCoefficientAt(delay + 1, delay, 0, 16));
        Assert.Equal(2, FadeCoefficientAt(delay + 2, delay, 0, 16));
        Assert.Equal(14, FadeCoefficientAt(7 * (delay + 2), delay, 0, 16));
        Assert.Equal(16, FadeCoefficientAt(8 * (delay + 2), delay, 0, 16));
        Assert.Equal(0, FadeCoefficientAt(end, delay, 16, 0));
    }

    [Theory]
    [InlineData(95, 14)]
    [InlineData(96, 16)]
    [InlineData(263, 16)]
    [InlineData(755, 16)]
    [InlineData(756, 16)]
    [InlineData(773, 16)]
    [InlineData(774, 14)]
    [InlineData(899, 2)]
    [InlineData(900, 0)]
    public void PokemonPalettesKeepTheirOriginalColorOutsideTheSourceWhiteBlend(int tick, int white) =>
        Assert.Equal(white, At(tick, NoSpray).Post.WhiteCoefficient);

    [Fact]
    public void TheGraphicsTailWaitsForTheCallerToAdvanceThroughTheAudioGuard()
    {
        Assert.Equal(Stage.Spray, At(906, NoSpray).Phase);
        Assert.Equal(Stage.EvolutionSound, At(907, NoSpray).Phase);
        Assert.True(At(907, NoSpray).Background.Visible);
        Assert.Equal(Stage.RestoreScreen, At(908, NoSpray).Phase);
        Assert.False(At(908, NoSpray).Background.Visible);
        Assert.Equal(16, At(908, NoSpray).PlainBlackCoefficient);
        Assert.Equal(0, At(929, NoSpray).PlainBlackCoefficient);
        Assert.Equal(Stage.ReadyForPostCry, At(930, NoSpray).Phase);
        Assert.True(At(930, NoSpray).Post.Visible);
        Assert.Equal(0, At(930, NoSpray).Post.WhiteCoefficient);
    }

    [Theory]
    [InlineData(26, -1)]
    [InlineData(27, 0)]
    [InlineData(35, 1)]
    [InlineData(123, 11)]
    [InlineData(124, 13)]
    [InlineData(725, 48)]
    [InlineData(733, 48)]
    public void BackgroundRowsHonorPostIncrementDelaysAndExclusiveEnds(int tick, int row) =>
        Assert.Equal(row, At(tick, NoSpray).Background.PaletteRow);

    [Fact]
    public void BackgroundPaletteLoadsOverwriteTheFadeAfterItsPass()
    {
        var first = At(0, NoSpray).Background;
        Assert.Equal((11, 16, 4, 15), (first.InnerX, first.InnerY, first.OuterX, first.OuterY));
        var final = At(733, NoSpray).Background;
        Assert.Equal((0, 0, 256, 0), (final.InnerX, final.InnerY, final.OuterX, final.OuterY));
        Assert.Equal(0, At(725, NoSpray).Background.WhiteCoefficient);
        Assert.Equal(0, At(726, NoSpray).Background.WhiteCoefficient);
        Assert.Equal(4, At(727, NoSpray).Background.WhiteCoefficient);
        Assert.Equal(8, final.FirstBlend);
        Assert.Equal(8, final.SecondBlend);
    }

    [Fact]
    public void SprayUsesOnlyCompleteRecordedDrawBatchesAndConsumesTheUnusedIdDraw()
    {
        ushort[] draws = new ushort[SprayDrawCount];
        draws[0] = 6;
        draws[1] = 63;
        draws[16] = 65535; // Evaluated id parameter, not velocity or amplitude.
        draws[17] = 5;
        draws[18] = 3;
        Assert.Empty(CreateSpray(ReadOnlySpan<ushort>.Empty));
        Assert.Equal(8, CreateSpray(draws.AsSpan(0, 16)).Count);
        Assert.Equal(9, CreateSpray(draws.AsSpan(0, 19)).Count);

        var particles = CreateSpray(draws);
        Assert.Equal(56, particles.Count);
        Assert.Equal(new SprayParticle(0, 1, -3, 111), particles[0]);
        Assert.Equal(new SprayParticle(8, 2, -2, 51), particles[8]);
        Assert.Equal(32, particles[38].LocalSpawnAge);
        Assert.Equal(34, particles[39].LocalSpawnAge);
        Assert.Equal(50, particles[55].LocalSpawnAge);
        Assert.Equal(160, Enumerable.Range(0, 129).Sum(SprayDrawCountAt));
        Assert.Equal(16, SprayDrawCountAt(1));
        Assert.Equal(0, SprayDrawCountAt(33));
        Assert.Equal(3, SprayDrawCountAt(50));
        Assert.Equal(0, SprayDrawCountAt(51));

        Assert.Throws<ArgumentException>(() => CreateSpray(draws.AsSpan(0, 15)));
        Assert.Throws<ArgumentException>(() => CreateSpray(draws.AsSpan(0, 17)));
        Assert.Empty(At(930, particles, 668).Particles);
    }

    [Theory]
    [InlineData("Spiral", 0, 2, 168, 88, 31, 20)]
    [InlineData("Spiral", 0, 3, 167, 89, 31, 1)]
    [InlineData("Spiral", 0, 42, 100, 63, 27, 20)]
    [InlineData("Spiral", 0, 82, 120, 10, 22, 1)]
    [InlineData("Spiral", 2, 3, 72, 87, 31, 20)]
    [InlineData("Spiral", 31, 58, 138, 99, 31, 1)]
    [InlineData("Spiral", 31, 138, 112, 8, 22, 20)]
    [InlineData("Arc", 0, 165, 128, 8, 25, 1)]
    [InlineData("Arc", 0, 166, 128, 8, 25, 1)]
    [InlineData("Arc", 0, 174, 156, 24, 25, 1)]
    [InlineData("Arc", 0, 185, 166, 88, 25, 1)]
    [InlineData("Arc", 53, 170, 112, 8, 25, 1)]
    [InlineData("Arc", 53, 190, 74, 88, 25, 1)]
    [InlineData("Circle", 0, 674, 240, 56, 31, 1)]
    [InlineData("Circle", 0, 675, 235, 67, 31, 1)]
    [InlineData("Circle", 0, 701, 109, 61, 31, 1)]
    [InlineData("Circle", 16, 706, 240, 56, 31, 1)]
    [InlineData("Circle", 16, 719, 124, 71, 31, 1)]
    [InlineData("Circle", 31, 708, 221, 36, 31, 1)]
    [InlineData("Spray", 0, 725, 120, 57, 31, 20)]
    [InlineData("Spray", 0, 726, 119, 55, 31, 20)]
    [InlineData("Spray", 0, 727, 118, 52, 31, 20)]
    [InlineData("Spray", 0, 788, 57, -38, 25, 20)]
    [InlineData("Spray", 0, 789, 56, -38, 25, 1)]
    [InlineData("Spray", 0, 852, -7, 86, 20, 1)]
    [InlineData("Spray", 39, 758, 120, 57, 31, 20)]
    [InlineData("Spray", 55, 901, 247, 87, 20, 1)]
    public void ParticleOamMatchesTheStaticCallbackOracle(
        string family, int ordinal, int tick, int x, int y, int matrix, int subpriority)
    {
        // Python oracle walks each source callback and reads the frozen integer gSineTable.
        ushort[] draws = new ushort[SprayDrawCount];
        draws[0] = 6;
        draws[1] = 63;
        var kind = Enum.Parse<ParticleKind>(family);
        var particle = Assert.Single(At(tick, CreateSpray(draws)).Particles,
            frame => frame.Kind == kind && frame.Ordinal == ordinal);
        Assert.Equal((x, y, matrix, subpriority), (particle.X, particle.Y, particle.Matrix, particle.Subpriority));
        Assert.Equal(1, particle.Priority);
        Assert.Equal((4, 4), particle.SourcePixel(0, 0));
    }

    [Theory]
    [InlineData("Spiral", 0, 83)]
    [InlineData("Arc", 0, 186)]
    [InlineData("Circle", 0, 702)]
    [InlineData("Circle", 16, 720)]
    [InlineData("Spray", 0, 853)]
    [InlineData("Spray", 55, 902)]
    public void ParticleDestructionPrecedesTheFinalOam(string family, int ordinal, int tick)
    {
        var kind = Enum.Parse<ParticleKind>(family);
        var spray = CreateSpray(new ushort[SprayDrawCount]);
        Assert.DoesNotContain(At(tick, spray).Particles, frame => frame.Kind == kind && frame.Ordinal == ordinal);
    }

    [Fact]
    public void SignedSprayVelocityTruncatesTowardZeroAndSpawnWaitsForTheNextOam()
    {
        SprayParticle[] particle = [new(0, 1, -1, 48)];
        Assert.DoesNotContain(At(724, particle).Particles, item => item.Kind == ParticleKind.Spray);
        Assert.Equal(120, Assert.Single(At(726, particle).Particles).X);
        Assert.Equal(119, Assert.Single(At(728, particle).Particles).X);
    }

    private static string Boolean(bool value) => value ? "true" : "false";
}
