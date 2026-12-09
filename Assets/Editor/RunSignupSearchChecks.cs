using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DatePrecision = RaceDiscoveryController.DatePrecision;

[InitializeOnLoad]
public static class RunSignupSearchChecks
{
    static RunSignupSearchChecks()
    {
        EditorApplication.delayCall += () => {
            const string request = "Library/RunSignupSearchChecks.request";
            if (File.Exists(request)) { File.Delete(request); Validate(); }
        };
    }

    [MenuItem("Tools/Erny/Validate RunSignup Search Mapping")]
    public static void Validate()
    {
        var filters = new RaceDiscoveryController.SearchFilters {
            name = "5K", country = "US", unit = "mi", minDistance = "1", maxDistance = "10",
            fromDate = new DateTime(2026, 12, 14), toDate = new DateTime(2027, 2, 6)
        };
        var urls = RunSignupRaceSearch.BuildUrls(filters, 2, new DateTime(2026,11,23));
        Require(urls.Count == 3 && urls.All(u => u.Contains("start_date=2026-12-14") && u.Contains("end_date=2027-02-06") && u.Contains("page=2")), "Exact cross-year date range or paging mapping failed");
        Require(urls.All(u => !u.Contains("api_secret") && !u.Contains("password")), "Credentials must not be embedded");
        Require(urls.Any(u => u.Contains("min_distance=1.60934") && u.Contains("max_distance=16.09344")), "Miles to kilometers conversion failed");
        var now = new DateTime(2026, 12, 3);
        Require(RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/02/2026", "01:23:45", now) &&
                RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/02/2026", "25:00:00", now),
            "Past races with a recorded finish time should open the card");
        Require(!RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/02/2026", "00:00:00", now) &&
                !RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/02/2026", null, now) &&
                !RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/02/2026", "01:99:00", now) &&
                !RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/03/2026", "01:23:45", now) &&
                !RunSignupRaceSearch.ShouldOpenDiscoveredRaceCard("12/04/2026", "01:23:45", now),
            "Missing or invalid finish times, today, and future races should open Edit");
        var unfiltered = RunSignupRaceSearch.BuildUrls(new RaceDiscoveryController.SearchFilters(), 1, now).Single();
        Require(unfiltered.Contains("start_date=2026-12-03") && !unfiltered.Contains("end_date="), "Clearing date filters should restore upcoming races");
        CheckRange(new RaceDiscoveryController.SearchFilters
            { fromDate = new DateTime(2027, 7, 1), fromPrecision = DatePrecision.Year },
            "2027-01-01", "2027-12-31");
        CheckRange(new RaceDiscoveryController.SearchFilters
            { toDate = new DateTime(2028, 2, 1), toPrecision = DatePrecision.Month },
            "2028-02-01", "2028-02-29");
        CheckRange(new RaceDiscoveryController.SearchFilters
            { fromDate = new DateTime(2026, 12, 18), toDate = new DateTime(2027, 1, 1), toPrecision = DatePrecision.Month },
            "2026-12-18", "2027-01-31");
        CheckRange(new RaceDiscoveryController.SearchFilters
            { fromDate = new DateTime(2027, 4, 17), toDate = new DateTime(2027, 4, 17) },
            "2027-04-17", "2027-04-17");
        var pastEnd = RunSignupRaceSearch.BuildUrls(new RaceDiscoveryController.SearchFilters { toDate = new DateTime(2024, 2, 29) }, 1, now).Single();
        Require(pastEnd.Contains("start_date=1900-01-01") && pastEnd.Contains("end_date=2024-02-29"), "Historical To-only bounds should be valid");
        bool invalidRange = false;
        try
        {
            RunSignupRaceSearch.BuildUrls(new RaceDiscoveryController.SearchFilters
                { fromDate = new DateTime(2027, 1, 1), toDate = new DateTime(2026, 12, 31) }, 1, now);
        }
        catch (ArgumentException) { invalidRange = true; }
        Require(invalidRange, "Reversed dates should not be sent to RunSignup");
        var rows = RunSignupRaceSearch.Parse("{\"races\":[{\"race\":{\"race_id\":1,\"name\":\"Race &amp; Run\",\"next_date\":\"12/16/2026\",\"address\":{\"city\":\"Ballwin\",\"state\":\"MO\"},\"events\":[{\"distance\":\"5K\",\"event_type\":\"Running\"}]}}]}");
        Require(rows.Count == 1 && rows[0].name == "Race & Run" && rows[0].date == "Wed 12/16/26" && rows[0].distances == "5K", "Response mapping failed");
        var weekendJson =
            "{\"races\":[{\"race\":{\"race_id\":12,\"name\":\"Weekend Run\",\"next_date\":\"10/24/2026\",\"events\":[" +
            "{\"name\":\"10K\",\"distance\":\"10K\",\"event_type\":\"running_race\",\"start_time\":\"2026-10-24T23:15:00-05:00\"}," +
            "{\"name\":\"Half\",\"distance\":\"13.1 Miles\",\"event_type\":\"trail_race\",\"start_time\":\"10/25/2026 9:00 AM\"}]}}]}";
        var days = RunSignupRaceSearch.Parse(weekendJson);
        var date = new DateTime(2026, 10, 25);
        var exact = RunSignupRaceSearch.Parse(weekendJson, out int rawWeekend, date, date);
        Require(rawWeekend == 1 && exact.Count == 1 && exact[0].sortDate == date
            && exact[0].entries.Length == 1 && exact[0].distances == "13.1 Miles", "Only the matching race day should be shown");
        Require(RunSignupRaceSearch.Parse(weekendJson, out _, date.AddYears(1), date.AddYears(1)).Count == 0,
            "An event in the same month and day of another year must not match");
        Require(days[0].entries.Length == 2 && days[0].entries[0].date == new DateTime(2026, 10, 24)
            && days[0].entries[1].date == new DateTime(2026, 10, 25), "Use the selected event's local race day");
        var imported = RunSignupRaceSearch.ImportDistance(days[0].entries[1].distance, out string type);
        Require(days[0].entries[0].startTime == "2026-10-24T23:15:00-05:00"
            && days[0].entries[1].startTime == "10/25/2026 9:00 AM", "Keep the original scheduled start time");
        Require(type == "HALFATHON" && imported.istance == "13.10.00" && imported.unit == "mi", "Race distance mapping failed");
        var running = RunSignupRaceSearch.Parse(
            "{\"races\":[{\"race\":{\"name\":\"Swim festival\",\"events\":[{\"name\":\"Open water swim\",\"event_type\":\"swim\"}]}},"
            + "{\"race\":{\"name\":\"Mixed festival\",\"events\":[{\"name\":\"Ride\",\"event_type\":\"bike_race\",\"distance\":\"50K\"},"
            + "{\"name\":\"Trail run\",\"event_type\":\"trail_race\",\"distance\":\"10K\"},"
            + "{\"name\":\"Virtual run\",\"event_type\":\"virtual_race\",\"distance\":\"5K\"},"
            + "{\"name\":\"Virtual swim\",\"event_type\":\"virtual_race\",\"distance\":\"1K\"},"
            + "{\"name\":\"Volunteer\",\"event_type\":\"running_race\",\"volunteer\":\"T\"}]}}]}", out int rawCount);
        Require(rawCount == 2 && running.Count == 1 && running[0].entries.Length == 2
            && running[0].distances == "10K   5K", "Only running entries should be shown without losing the raw page count");
        Require(RunSignupRaceSearch.Parse("{\"races\":[]}").Count == 0, "Empty results handling failed");
        bool rejected = false;
        try { RunSignupRaceSearch.Parse("{\"error\":\"invalid parameters\"}"); }
        catch (FormatException) { rejected = true; }
        Require(rejected, "API errors must not look like empty results");
        const string importUrl = "https://runsignup.com/Race/US/Example";
        Require(RunSignupRaceSearch.CategoryForEditedRace(importUrl, "00.06.20", "mi", "OTHER") == "10K",
            "6.20 miles on a RunSignup import should select 10K");
        Require(RunSignupRaceSearch.CategoryForEditedRace(importUrl, "00.06.20", "km", "OTHER") == "5K",
            "Metric values should not be converted from miles");
        Require(RunSignupRaceSearch.CategoryForEditedRace(importUrl, "00.13.10", "mi", "OTHER") == "HALFATHON",
            "A half marathon should use the existing PR category identifier");
        Require(RunSignupRaceSearch.CategoryForEditedRace(importUrl, "00.26.20", "mi", "OTHER") == "MARATHON" &&
                RunSignupRaceSearch.CategoryForEditedRace(importUrl, "00.14.60", "km", "OTHER") == "15K",
            "The remaining supported distances should use their existing categories");
        Require(RunSignupRaceSearch.CategoryForEditedRace(importUrl, "00.00.00", "km", "10K") == "OTHER",
            "Clearing a RunSignup distance should restore Other");
        Require(RunSignupRaceSearch.CategoryForEditedRace(null, "00.06.20", "mi", "OBSTACLE") == "OBSTACLE" &&
                RunSignupRaceSearch.CategoryForEditedRace("https://runsignup.com.example.org/Race", "00.06.20", "mi", "OTHER") == "OTHER",
            "Races without the RunSignup import marker must not be reclassified");
        File.WriteAllText("Library/RunSignupSearchChecks.result", "PASS: search, race days, API errors, and RunSignup-only edit categories");
        Debug.Log("RunSignup search mapping checks passed.");

        void CheckRange(RaceDiscoveryController.SearchFilters range, string start, string end)
        {
            var url = RunSignupRaceSearch.BuildUrls(range, 1, now).Single();
            Require(url.Contains("start_date=" + start) && url.Contains("end_date=" + end),
                "Expected an inclusive date range of " + start + " to " + end);
        }
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
