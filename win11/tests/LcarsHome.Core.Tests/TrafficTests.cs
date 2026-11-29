using System.Text.Json.Nodes;
using LcarsHome.Core.Traffic;

namespace LcarsHome.Core.Tests;

public class TrafficTests
{
    // What a Waze Travel Time sensor looks like (made-up places)
    private const string State = """
        {"entity_id":"sensor.travel_time_work","state":"29.2333333333333",
         "attributes":{"state_class":"measurement","duration":29.233333333333334,"distance":33.514,
           "route":"S100 - Centrum; A10; A2 - E35","origin":"52.37,4.89","destination":"52.09,5.12",
           "unit_of_measurement":"min","attribution":"Powered by Waze","device_class":"duration","friendly_name":"Travel Time Work"},
         "last_updated":"2026-11-29T19:39:03.023293+00:00"}
        """;

    [Fact]
    public void ParsesWazeSensor()
    {
        var r = TravelTimes.ParseState(JsonNode.Parse(State)!, "");
        Assert.Equal("sensor.travel_time_work", r.EntityId);
        Assert.Equal("Travel Time Work", r.Name);
        Assert.Equal(29.23, r.Minutes!.Value, 2);
        Assert.Equal(33.514, r.Distance!.Value, 3);
        Assert.Equal(["S100 - Centrum", "A10", "A2 - E35"], r.Roads);
        Assert.Equal("https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&route=52.37%2C4.89%3B52.09%2C5.12", r.MapAddress);
        Assert.NotNull(r.Updated);
    }

    [Fact]
    public void NameFromSettingsWins()
    {
        Assert.Equal("To Work", TravelTimes.ParseState(JsonNode.Parse(State)!, "To Work").Name);
    }

    [Fact]
    public void StateInSecondsWithoutDuration()
    {
        var r = TravelTimes.ParseState(JsonNode.Parse("""{"entity_id":"sensor.x","state":"600","attributes":{"unit_of_measurement":"s"}}""")!, "X");
        Assert.Equal(10, r.Minutes);
        Assert.Null(r.MapAddress);
    }

    [Fact]
    public void UnavailableSensorHasNoTime()
    {
        var r = TravelTimes.ParseState(JsonNode.Parse("""{"entity_id":"sensor.x","state":"unavailable","attributes":{}}""")!, "X");
        Assert.Null(r.Minutes);
        Assert.Equal(TrafficLevel.Unknown, new TravelReport(r, 20).Level(5));
    }

    [Fact]
    public void ParsesHistory()
    {
        var h = JsonNode.Parse("""
            [[{"entity_id":"sensor.x","state":"25.5","attributes":{"unit_of_measurement":"min"},"last_changed":"2026-11-28T07:00:00+00:00"},
              {"state":"31","last_changed":"2026-11-28T07:10:00+00:00"},
              {"state":"unavailable","last_changed":"2026-11-28T07:20:00+00:00"},
              {"state":"24","last_changed":"2026-11-28T07:30:00+00:00"}]]
            """);
        Assert.Equal([25.5, 31, 24], TravelTimes.ParseHistory(h));
        Assert.Empty(TravelTimes.ParseHistory(JsonNode.Parse("[]")));
    }

    [Fact]
    public void NormalIsTwentiethPercentile()
    {
        Assert.Null(TravelTimes.NormalMinutes([20, 21]));
        // 0..100: the 20th percentile is 20
        Assert.Equal(20, TravelTimes.NormalMinutes(Enumerable.Range(0, 101).Select(i => (double)i).ToArray()));
        Assert.Equal(25, TravelTimes.NormalMinutes([25, 25, 25, 40, 60]));
    }

    [Theory]
    [InlineData(25.0, 25.0, TrafficLevel.Free)]
    [InlineData(27.0, 25.0, TrafficLevel.Free)]
    [InlineData(28.0, 25.0, TrafficLevel.Busy)]
    [InlineData(31.0, 25.0, TrafficLevel.Jam)]
    [InlineData(90.0, 85.0, TrafficLevel.Free)] // 5 minutes on a long trip is only 6 % slower
    [InlineData(30.0, null, TrafficLevel.Unknown)]
    public void Classifies(double minutes, double? normal, TrafficLevel level)
    {
        Assert.Equal(level, TravelTimes.Classify(minutes, normal, 5));
    }

    [Fact]
    public void DelayAndArrival()
    {
        var route = TravelTimes.ParseState(JsonNode.Parse(State)!, "");
        var report = new TravelReport(route, 25);
        Assert.Equal(4.23, report.DelayMinutes!.Value, 2);
        Assert.Equal(0, new TravelReport(route, 40).DelayMinutes);
        var now = new DateTime(2026, 11, 30, 7, 30, 0);
        Assert.Equal(now.AddMinutes(route.Minutes!.Value), report.ArrivalFrom(now));
    }

    [Fact]
    public void MapWithPlaceNames()
    {
        Assert.Equal("https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&from=Amsterdam&to=Utrecht%20Centraal",
            TravelTimes.MapAddress("Amsterdam", "Utrecht Centraal"));
    }
}
