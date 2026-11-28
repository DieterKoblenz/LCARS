using LcarsHome.Core.Trains;

namespace LcarsHome.Core.Tests;

public class NsTests
{
    private const string Sample = """
        {"payload":{"source":"PPV","departures":[
          {"direction":"Roermond","name":"NS 3961","plannedDateTime":"2026-11-28T22:47:00+0100","actualDateTime":"2026-11-28T22:50:00+0100",
           "plannedTrack":"3b","actualTrack":"4","product":{"longCategoryName":"Intercity"},"trainCategory":"IC","cancelled":false,
           "messages":[{"message":"Rijdt niet verder dan Echt","style":"WARNING"}]},
          {"direction":"Heerlen","plannedDateTime":"2026-11-28T22:55:00+0100","plannedTrack":"1",
           "product":{"longCategoryName":"Sprinter"},"cancelled":true,"messages":[]}
        ]}}
        """;

    [Fact]
    public void ParsesDepartures()
    {
        var list = NsDepartures.Parse(Sample);
        Assert.Equal(2, list.Count);
        var ic = list[0];
        Assert.Equal("Roermond", ic.Direction);
        Assert.Equal(3, ic.DelayMinutes);
        Assert.True(ic.TrackChanged);
        Assert.Equal("4", ic.Track);
        Assert.Equal("Intercity", ic.Category);
        Assert.True(Assert.Single(ic.Messages).Serious);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 22, 47, 0, TimeSpan.FromHours(1)).LocalDateTime, ic.Planned);

        var spr = list[1];
        Assert.True(spr.Cancelled);
        Assert.Equal(0, spr.DelayMinutes);
        Assert.False(spr.TrackChanged);
    }
}
