using System;
using System.Collections.Generic;

namespace TheArtifacts.Core.Account
{
    /// <summary>Where a landmark stands in the world, and how close a visitor must come (GDD 6.1).</summary>
    public sealed class LandmarkPlace
    {
        public string GuardianId;
        public double Latitude, Longitude;
        /// <summary>A visitor within this many metres is at the landmark.</summary>
        public double RadiusMetres;
        /// <summary>A position fix less certain than this (metres) is not taken.</summary>
        public double MaxAccuracyMetres;
        /// <summary>Indoors, where a position fix is poor: the radius and the accuracy allowed are wider.</summary>
        public bool Indoors;
    }

    public enum LocationResult
    {
        /// <summary>At the landmark.</summary>
        InRange,
        /// <summary>Not close enough.</summary>
        TooFar,
        /// <summary>The position fix is too uncertain to tell (or there is none).</summary>
        PoorAccuracy,
        /// <summary>No landmark is registered for this Guardian (the boss has none).</summary>
        NoLandmark,
    }

    /// <summary>
    /// The mobile check-in's test of place (GDD 6.1, Q2) [DECIDED 2026-12-03 by the student, on the Tech Lead's
    /// recommendation]: a visitor is at a landmark within 50 m of it on a fix good to 50 m; a landmark indoors, where
    /// a fix is poor, takes 120 m on a fix good to 100 m (the student: widen the radius rather than use a code).
    /// The prototype does not guard against a faked position. A check-in that passes is recorded as a "gps" visit by
    /// <see cref="Progress.CheckIn"/>, whose rules (one quest per landmark, the week's rest after a win) are unchanged.
    /// </summary>
    public static class LocationRules
    {
        public const double Radius = 50, MaxAccuracy = 50, IndoorRadius = 120, IndoorMaxAccuracy = 100;

        /// <summary>
        /// The prototype's landmarks. Positions are read off a map and are approximate: each is to be checked by
        /// standing at the landmark with the phone (the check-in screen shows the distance it measures).
        /// </summary>
        public static readonly IReadOnlyList<LandmarkPlace> Places = new[]
        {
            // The Alma Mater statue, on the steps of Low Library.
            Outdoors("alma_mater", 40.80781, -73.96207),
            // The Scholars' Lion, by Havemeyer Hall and the Dodge Fitness Center.
            Outdoors("columbia_lion", 40.80960, -73.96195),
            // The Columbia bookstore, in Lerner Hall on Broadway at 115th Street.
            new LandmarkPlace { GuardianId = "book_keeper", Latitude = 40.80685, Longitude = -73.96412, RadiusMetres = IndoorRadius, MaxAccuracyMetres = IndoorMaxAccuracy, Indoors = true },
        };

        static LandmarkPlace Outdoors(string guardianId, double latitude, double longitude) =>
            new LandmarkPlace { GuardianId = guardianId, Latitude = latitude, Longitude = longitude, RadiusMetres = Radius, MaxAccuracyMetres = MaxAccuracy };

        public static LandmarkPlace PlaceOf(string guardianId)
        {
            foreach (var place in Places) if (place.GuardianId == guardianId) return place;
            return null;
        }

        /// <summary>Metres between two positions over the ground (the haversine formula on a sphere of the Earth's mean radius).</summary>
        public static double DistanceMetres(double latitude1, double longitude1, double latitude2, double longitude2)
        {
            const double earth = 6371008.8, rad = Math.PI / 180.0;
            var dLat = (latitude2 - latitude1) * rad;
            var dLon = (longitude2 - longitude1) * rad;
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                    + Math.Cos(latitude1 * rad) * Math.Cos(latitude2 * rad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * earth * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        }

        /// <summary>Metres from a position to a landmark; null when the Guardian has none.</summary>
        public static double? DistanceTo(string guardianId, double latitude, double longitude) =>
            PlaceOf(guardianId) is LandmarkPlace place ? DistanceMetres(latitude, longitude, place.Latitude, place.Longitude) : (double?)null;

        /// <summary>The landmark nearest a position, with its distance in metres.</summary>
        public static (LandmarkPlace Place, double Metres) Nearest(double latitude, double longitude)
        {
            LandmarkPlace best = null;
            var least = double.MaxValue;
            foreach (var place in Places)
            {
                var d = DistanceMetres(latitude, longitude, place.Latitude, place.Longitude);
                if (d < least) { least = d; best = place; }
            }
            return (best, least);
        }

        /// <summary>Is a visitor at this position at the Guardian's landmark?</summary>
        /// <param name="accuracyMetres">How uncertain the position fix is, as the device reports it (metres); negative or not a number when it has no fix.</param>
        public static LocationResult Check(string guardianId, double latitude, double longitude, double accuracyMetres)
        {
            var place = PlaceOf(guardianId);
            if (place == null) return LocationResult.NoLandmark;
            if (!(accuracyMetres >= 0) || accuracyMetres > place.MaxAccuracyMetres
                || double.IsNaN(latitude) || double.IsNaN(longitude)) return LocationResult.PoorAccuracy;
            return DistanceMetres(latitude, longitude, place.Latitude, place.Longitude) <= place.RadiusMetres
                ? LocationResult.InRange : LocationResult.TooFar;
        }

        /// <summary>
        /// The whole check-in: when the visitor is at the landmark the visit is recorded as "gps" and the dungeon opens
        /// by <see cref="Progress.CheckIn"/>'s rules. Anywhere else the profile is left as it is and Visit is null.
        /// </summary>
        public static (LocationResult Place, CheckInResult? Visit) CheckIn(PlayerProfile profile, string guardianId,
            double latitude, double longitude, double accuracyMetres, DateTime utcNow)
        {
            var where = Check(guardianId, latitude, longitude, accuracyMetres);
            if (where != LocationResult.InRange) return (where, null);
            return (where, Progress.CheckIn(profile, guardianId, "gps", utcNow));
        }
    }
}
