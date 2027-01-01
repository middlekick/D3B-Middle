using D3B.App.Controls.WorldMaps;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.World;

namespace D3B.App.Tests.ViewModels.World;

/// <summary>The zones' color: the figures of the prices' page, grey where nobody played, paler where little was (D807).</summary>
public sealed class WorldShadesViewModelTests
{
    private readonly Localizer _localizer = new(Localizer.French);

    private static FarmZoneViewModel Place(int id, double perHour, ZoneTrust trust)
    {
        return new FarmZoneViewModel(_ => { }) { Id = id, Name = "Zone " + id, PerHour = perHour, PerHourText = perHour + " kamas/h", Ranked = perHour, IsMeasured = trust is not ZoneTrust.Reckoned, Trust = trust, TrustText = trust.ToString() };
    }

    [Fact]
    public void AZoneNeverPlayedIsGreyAndThePlayedOnesGoFromRedToGreenPalerWithFewerHours()
    {
        var shades = new WorldShadesViewModel(_localizer);
        var places = new[] { Place(1, 100_000, ZoneTrust.Reproduced), Place(2, 1_000, ZoneTrust.Fragile), Place(3, 500_000, ZoneTrust.Reckoned) };

        shades.Choose(WorldShadeKind.Kamas);
        shades.Refresh(places, 1, id => [(id, 0), (id, 1)]);

        var (best, worst, unplayed) = (shades.Shades[0].Color, shades.Shades[1].Color, shades.Shades[2].Color);

        Assert.True(best.G > best.R);
        Assert.True(worst.R > worst.G);
        Assert.True(best.A > worst.A);

        // Grey, whatever it is reckoned at, and out of the scale the others are judged on.
        Assert.InRange(Math.Abs(unplayed.R - unplayed.G), 0, 12);
        Assert.Equal("Zone 1 : 100000 kamas/h (Reproduced)", shades.Describe(1, 1));
        Assert.Equal("Zone 3 : jamais jouée, calculée à 500000 kamas/h", shades.Describe(3, 0));
        Assert.Null(shades.Describe(4, 0));

        shades.Choose(WorldShadeKind.None);
        shades.Refresh(places, 1, id => [(id, 0)]);
        Assert.Empty(shades.Shades);
        Assert.Null(shades.Describe(1, 0));
    }

    [Fact]
    public void AShareIsJudgedAloneAndTheLessTheBetter()
    {
        Assert.Equal(1, WorldShadesViewModel.LevelOf(0, 0, WorldShadeKind.Losses));
        Assert.Equal(0, WorldShadesViewModel.LevelOf(0.4, 0.4, WorldShadeKind.Losses));
        Assert.Equal(0.5, WorldShadesViewModel.LevelOf(0.25, 0.9, WorldShadeKind.Travel), 3);

        var place = Place(1, 1, ZoneTrust.Fair);

        // Played before the times were kept: nothing to tell, rather than none spent walking.
        Assert.Null(WorldShadesViewModel.ValueOf(place, WorldShadeKind.Travel));
        place.Losses = 0.1;
        Assert.Equal(0.1, WorldShadesViewModel.ValueOf(place, WorldShadeKind.Losses));
    }

    [Fact]
    public void SquaresSideBySideAreDrawnAsOne()
    {
        Assert.Equal([(1, 0, 2), (4, 0, 1), (1, 1, 1)], WorldMapShade.SpansOf([(2, 0), (1, 0), (4, 0), (1, 1), (1, 0)]));
    }
}
