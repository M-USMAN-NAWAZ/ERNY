using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using Newtonsoft.Json.Linq;
using UnityEngine;
using DatePrecision = RaceDiscoveryController.DatePrecision;

public static class RunSignupRaceSearch
{
    public const int PageSize = 50;
    private static readonly CultureInfo US = CultureInfo.GetCultureInfo("en-US");
    internal const string ImportLinkTitle = "Erny RunSignup Import";

    private static readonly (decimal Km, string Type)[] RecordDistances =
    {
        (5m, "5K"), (10m, "10K"), (15m, "15K"), (21.0975m, "HALFATHON"), (42.195m, "MARATHON")
    };

    internal static bool IsRunSignupImport(string importUrl) =>
        Uri.TryCreate(importUrl, UriKind.Absolute, out var address) &&
        (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp) &&
        (address.Host.Equals("runsignup.com", StringComparison.OrdinalIgnoreCase) ||
         address.Host.EndsWith(".runsignup.com", StringComparison.OrdinalIgnoreCase));

    public static string CategoryForEditedRace(string importUrl, string distance, string unit, string currentType)
    {
        if (!IsRunSignupImport(importUrl)) return currentType;
        var parts = distance?.Split('.');
        // The edit field groups hundredths as 00.06.20 for 6.20, not 0.0620.
        if (parts?.Length != 3 || parts.Any(part => part.Length < 1 || part.Length > 2) ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int hundreds) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int whole) ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int hundredths))
            return "OTHER";

        decimal km = hundreds * 100 + whole + hundredths / 100m;
        if (km <= 0) return "OTHER";
        if (unit == "mi") km *= 1.609344m;
        else if (unit != "km") return "OTHER";
        return RecordDistances.OrderBy(record => Math.Abs(record.Km - km)).First().Type;
    }

    internal static bool IsUnfinishedImport(string importUrl, string time, string eventDate) =>
        IsRunSignupImport(importUrl) && (!TimeSpan.TryParseExact(time, new[] { @"h\:mm\:ss", @"hh\:mm\:ss" },
            CultureInfo.InvariantCulture, out var elapsed) || elapsed <= TimeSpan.Zero ||
            (EventDateParser.TryParse(eventDate, out DateTime day) && day > EventDateParser.Today));

    public static bool ShouldOpenDiscoveredRaceCard(string eventDate, string time, DateTime today) =>
        EventDateParser.TryParse(eventDate, out DateTime day) && day < today.Date && HasRecordedFinishTime(time);

    internal static bool HasRecordedFinishTime(string time)
    {
        var parts = time?.Split(':');
        return parts?.Length == 3 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int hours) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minutes) && minutes < 60 &&
            int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) && seconds < 60 &&
            (hours > 0 || minutes > 0 || seconds > 0);
    }

    internal static bool NeedsRaceDetails(string importUrl, string distance, string time) =>
        IsRunSignupImport(importUrl) && (!HasNonZeroDigit(distance) || !HasNonZeroDigit(time));

    private static bool HasNonZeroDigit(string value) =>
        value != null && value.Any(c => c >= '1' && c <= '9');

    internal static DateTime PeriodBound(DateTime date, DatePrecision precision, bool from) => precision switch
    {
        DatePrecision.Year => from ? new DateTime(date.Year, 1, 1) : new DateTime(date.Year, 12, 31),
        DatePrecision.Month => new DateTime(date.Year, date.Month, from ? 1 : DateTime.DaysInMonth(date.Year, date.Month)),
        _ => date.Date
    };

    internal static DateTime SearchStart(RaceDiscoveryController.SearchFilters filters, DateTime today)
    {
        if (filters.fromDate is DateTime from) return PeriodBound(from, filters.fromPrecision, true);
        if (filters.toDate is DateTime to && filters.toPrecision != DatePrecision.Day)
            return PeriodBound(to, filters.toPrecision, true);
        return filters.toDate?.Date < today.Date
            ? new DateTime(RaceDiscoveryController.FirstCalendarYear, 1, 1) : today.Date;
    }

    internal static DateTime? SearchEnd(RaceDiscoveryController.SearchFilters filters)
    {
        if (filters.toDate is DateTime to) return PeriodBound(to, filters.toPrecision, false);
        if (filters.fromDate is DateTime from && filters.fromPrecision != DatePrecision.Day)
            return PeriodBound(from, filters.fromPrecision, false);
        return null;
    }

    // Public discovery endpoint; never embed the account API password in a player build.
    public static List<string> BuildUrls(RaceDiscoveryController.SearchFilters f, int page, DateTime today)
    {
        var common = new Dictionary<string, string> {
            { "format", "json" }, { "events", "T" }, { "sort", "date ASC" },
            { "results_per_page", PageSize.ToString() }, { "page", page.ToString() },
            { "country", f.country }, { "state", f.state }, { "zipcode", f.zip }, { "radius", f.radiusMiles },
            { "distance_units", "K" }, { "search_start_date_only", "T" }
        };
        var start = SearchStart(f, today);
        common["start_date"] = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (SearchEnd(f) is DateTime end)
        {
            if (end < start) throw new ArgumentException("From date must not be after To date.");
            common["end_date"] = end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        double minimum = 0, maximum = double.MaxValue;
        double factor = f.unit == "mi" ? 1.609344 : 1;
        if (double.TryParse(f.minDistance, NumberStyles.Float, CultureInfo.InvariantCulture, out double min)) minimum = min * factor;
        if (double.TryParse(f.maxDistance, NumberStyles.Float, CultureInfo.InvariantCulture, out double max)) maximum = max * factor;
        double typeDistance = 0;
        switch (f.raceType)
        {
            case "5K": typeDistance = 5; break;
            case "10K": typeDistance = 10; break;
            case "15K": typeDistance = 15; break;
            case "Half Marathon": typeDistance = 21.0975; break;
            case "Marathon": typeDistance = 42.195; break;
            case "Trail": common["event_type"] = "trail_race"; break;
            case "Obstacle": common["event_type"] = "obstacle_course"; break;
            case "Other": common["event_type"] = "other"; break;
        }
        if (typeDistance > 0)
        { minimum = Math.Max(minimum, typeDistance * .99); maximum = Math.Min(maximum, typeDistance * 1.01); }
        if (minimum > maximum) throw new ArgumentException("The selected race type is outside your distance range.");
        if (minimum > 0) common["min_distance"] = minimum.ToString("0.#####", CultureInfo.InvariantCulture);
        if (maximum != double.MaxValue) common["max_distance"] = maximum.ToString("0.#####", CultureInfo.InvariantCulture);
        if (f.raceType == "Fun Run") common["name"] = "Fun Run";
        var queries = new List<Dictionary<string,string>>();
        if (string.IsNullOrWhiteSpace(f.name)) queries.Add(common);
        else
        {
            var name = new Dictionary<string,string>(common); name["name"] = f.name; queries.Add(name);
            var city = new Dictionary<string,string>(common); city["city"] = f.name; queries.Add(city);
            string eventType = EventType(f.name);
            if (eventType != null) { var type = new Dictionary<string,string>(common); type["event_type"] = eventType; queries.Add(type); }
            if (TryDistance(f.name, out double distance))
            {
                var type = new Dictionary<string,string>(common);
                type["min_distance"] = Math.Max(minimum, distance * .99).ToString("0.#####", CultureInfo.InvariantCulture);
                type["max_distance"] = Math.Min(maximum, distance * 1.01).ToString("0.#####", CultureInfo.InvariantCulture);
                queries.Add(type);
            }
        }
        return queries.Select(q => "https://api.runsignup.com/rest/races?" + string.Join("&", q
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)))).ToList();
    }

    private static string EventType(string text)
    {
        switch (text.Trim().ToLowerInvariant()) {
            case "trail": return "trail_race";
            case "virtual": return "virtual_race";
            case "obstacle": return "obstacle_course";
            case "running": return "running_race";
            default: return null;
        }
    }
    private static bool TryDistance(string text, out double km)
    {
        switch (text.Trim().ToLowerInvariant()) {
            case "5k": km = 5; return true;
            case "10k": km = 10; return true;
            case "15k": km = 15; return true;
            case "half marathon": km = 21.0975; return true;
            case "marathon": km = 42.195; return true;
            default: km = 0; return false;
        }
    }

    public static List<RaceDiscoveryController.RaceResult> Parse(string json) => Parse(json, out _);

    private static bool IsRunningEvent(JToken entry)
    {
        if ((string)entry["volunteer"] == "T") return false;
        switch (((string)entry["event_type"])?.Trim().ToLowerInvariant())
        {
            case "running":
            case "running_race":
            case "running_only":
            case "trail_race":
            case "open_course_trail":
            case "ultra":
            case "obstacle_course":
                return true;
            case "virtual_race":
                var name = WebUtility.HtmlDecode((string)entry["name"]) ?? "";
                return System.Text.RegularExpressions.Regex.IsMatch(name,
                    @"\b(run|running|jog|marathon|ultramarathon)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                    && !System.Text.RegularExpressions.Regex.IsMatch(name,
                    @"\b(swim\w*|cycl\w*|bik\w*|triathlon|duathlon|walk\w*|hike|hiking)\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            default:
                return false;
        }
    }

    public static List<RaceDiscoveryController.RaceResult> Parse(string json, out int rawCount,
        DateTime? from = null, DateTime? to = null)
    {
        using var reader = new Newtonsoft.Json.JsonTextReader(new System.IO.StringReader(json));
        reader.DateParseHandling = Newtonsoft.Json.DateParseHandling.None;
        var root = JObject.Load(reader);
        if (root["error"] != null) throw new FormatException("RunSignup could not complete this search.");
        var list = root["races"] as JArray;
        if (list == null) throw new FormatException("RunSignup returned an unexpected response.");
        rawCount = list.Count;
        var results = new List<RaceDiscoveryController.RaceResult>();
        foreach (var item in list)
        {
            var r = item["race"];
            if (r == null || string.IsNullOrWhiteSpace((string)r["name"])) continue;
            var events = (r["events"] as JArray)?.OfType<JObject>().Where(IsRunningEvent).ToArray();
            if (events == null || events.Length == 0) continue;
            string dateText = (string)r["next_date"];
            if (string.IsNullOrWhiteSpace(dateText)) dateText = (string)events.FirstOrDefault()?["start_time"];
            EventDateParser.TryParse(dateText, out DateTime date);
            string endText = (string)r["next_end_date"];
            if (string.IsNullOrWhiteSpace(endText)) endText = (string)events.FirstOrDefault()?["end_time"];
            EventDateParser.TryParse(endText, out DateTime endDate);
            if (from.HasValue || to.HasValue)
            {
                // A listing can contain several editions or events. Show the matching running dates,
                // not the listing's overall next date when that date falls outside the search.
                var dated = events.Select(e => (entry: e,
                    day: EventDateParser.TryParse((string)e["start_time"], out var day) ? day : default)).ToArray();
                var matches = dated.Where(e => InRange(e.day, from, to)).OrderBy(e => e.day).ToArray();
                if (matches.Length > 0)
                {
                    events = matches.Select(e => e.entry).ToArray();
                    date = matches[0].day;
                    EventDateParser.TryParse((string)events[0]["end_time"], out endDate);
                }
                else if (dated.Any(e => e.day != default) || !InRange(date, from, to)) continue;
            }
            var address = r["address"];
            var distances = events.Select(e => (string)e["distance"]).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct();
            results.Add(new RaceDiscoveryController.RaceResult {
                id = (string)r["race_id"], name = WebUtility.HtmlDecode((string)r["name"]),
                date = date == default ? "Date to be confirmed" : date.ToString("ddd M/d/yy", US)
                    + (endDate.Date > date.Date ? " - " + endDate.ToString("M/d/yy", US) : ""),
                sortDate = date, location = string.Join(", ", new[] { (string)address?["city"], (string)address?["state"] }.Where(v => !string.IsNullOrWhiteSpace(v))),
                distances = string.Join("   ", distances), logoUrl = (string)r["logo_url"], url = (string)r["url"],
                entries = events.Select(e => {
                    var eventName = WebUtility.HtmlDecode((string)e["name"]);
                    var distance = (string)e["distance"];
                    var startTime = (string)e["start_time"];
                    return new RaceDiscoveryController.RaceEntry {
                        name = string.IsNullOrWhiteSpace(eventName) ? distance : eventName,
                        date = EventDateParser.TryParse(startTime, out DateTime day) ? day : date.Date,
                        distance = distance, startTime = startTime
                    };
                }).Where(e => !string.IsNullOrWhiteSpace(e.name)).ToArray()
            });
        }
        return results;
    }

    private static bool InRange(DateTime day, DateTime? from, DateTime? to) =>
        day != default && (!from.HasValue || day.Date >= from.Value.Date)
            && (!to.HasValue || day.Date <= to.Value.Date);

    public static eventgetter.Distance ImportDistance(string value, out string type)
    {
        var match = System.Text.RegularExpressions.Regex.Match(value ?? "",
            @"^\s*(\d+(?:\.\d+)?)\s*(k(?:m|ilometers?)?|mi(?:les?)?)\s*$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        type = "OTHER";
        if (!match.Success || !decimal.TryParse(match.Groups[1].Value, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out decimal amount) || amount <= 0 || Math.Round(amount, 4) >= 100)
            return new eventgetter.Distance { istance = "00.00.00", unit = "km" };
        bool miles = match.Groups[2].Value.StartsWith("mi", StringComparison.OrdinalIgnoreCase);
        decimal km = miles ? amount * 1.609344m : amount;
        if (Math.Abs(km - 5) < .1m) type = "5K";
        else if (Math.Abs(km - 10) < .1m) type = "10K";
        else if (Math.Abs(km - 15) < .1m) type = "15K";
        else if (Math.Abs(km - 21.1m) < .1m) type = "HALFATHON";
        else if (Math.Abs(km - 42.2m) < .1m) type = "MARATHON";
        string formatted = amount.ToString("00.0000", CultureInfo.InvariantCulture).Insert(5, ".");
        return new eventgetter.Distance { istance = formatted, unit = miles ? "mi" : "km" };
    }
}
