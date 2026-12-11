using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Race = PRracerecord.eventdata2send;

public static class ProfileRecordChecks
{
    [MenuItem("Tools/Erny/Validate Profile Records")]
    public static void Validate()
    {
        var select = typeof(PRracerecord).GetMethod("SelectProfileRecords", BindingFlags.Static | BindingFlags.NonPublic);
        var today = new DateTime(2026, 12, 11);
        List<Race> Select(params Race[] races) => (List<Race>)select.Invoke(null, new object[] { races, today });

        var blank5K = Entry("5K", " ");
        var zero5K = Entry("5K", "00:00:00");
        var future5K = Entry("5K", "00:01:00", "12/12/2026");
        var invalid5K = Entry("5K", "00:61:00");
        var badDate5K = Entry("5K", "00:01:00", "unknown");
        var previous5K = Entry("5K", "00:30:00");
        var fastest5K = Entry("5K", "0:25:30", "12/11/2026");
        var slowerMarathon = Entry("MARATHON", "10:00:00");
        var fastestMarathon = Entry("MARATHON", "9:30:00");
        var results = Select(zero5K, future5K, invalid5K, badDate5K, blank5K, previous5K, fastest5K,
            slowerMarathon, fastestMarathon);
        Require(results.Count == 2 && results.Contains(fastest5K) && results.Contains(fastestMarathon),
            "Each distance should use the fastest valid elapsed time, including a timed race today.");
        Require(Select(blank5K, zero5K, future5K, invalid5K, badDate5K).Count == 0,
            "A distance without an eligible time should not have a record.");
        Require(Select(zero5K, previous5K).Single() == previous5K,
            "After the fastest race is deleted, the next valid race should become the record.");
        Require(Select().Count == 0, "Deleting the last race should clear its record.");
        var longFinish = Entry("MARATHON", "25:00:00");
        Require(Select(longFinish).Single() == longFinish, "A finish over 24 hours should remain valid.");

        zero5K.time = "00:24:00";
        Require(Select(previous5K, zero5K).Single() == zero5K,
            "Saving the first valid finish time for a race should make it eligible.");
        Debug.Log("Profile record checks passed.");
    }

    private static Race Entry(string type, string time, string date = "12/10/2026") => new Race
    {
        eventType = type,
        eventDate = date,
        time = time,
        distance = new PRracerecord.Distance { istance = type == "MARATHON" ? "00.42.16" : "00.05.00", unit = "km" }
    };

    private static void Require(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
