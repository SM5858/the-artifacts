using System;
using System.Collections.Generic;

namespace TheArtifacts.Core.Account
{
    /// <summary>Where a landmark stands in the world, and how close a visitor must come (GDD 6.1).</summary>
    public sealed class LandmarkPlace
    {
        public string GuardianId;
        public double Latitude, Longitude;
        /// <summary>The same place on the campus map (<see cref="CampusGeo"/>).</summary>
        public double MapX, MapY;
        /// <summary>A visitor within this many metres is at the landmark.</summary>
        public double RadiusMetres;
        /// <summary>A position fix less certain than this (metres) is not taken.</summary>
        public double MaxAccuracyMetres;
        /// <summary>Indoors, where a position fix is poor: the radius and the accuracy allowed are wider.</summary>
        public bool Indoors;
        /// <summary>The place it belongs to, by which check-ins are gathered on the mobile globe.</summary>
        public string Region;
    }

    /// <summary>Something the phone tells the player without being opened (<see cref="LocationRules.Alerts"/>).</summary>
    public sealed class LandmarkAlert
    {
        public LandmarkPlace Place;
        /// <summary>Told on coming within this many metres of the landmark; 0 for an alert told at a time instead.</summary>
        public double WithinMetres;
        /// <summary>Told at this moment (UTC): the landmark's dungeon can be reopened from then. Null for an alert of place.</summary>
        public DateTime? AtUtc;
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
        /// The prototype's landmarks, each a point of the campus map (map units; the statues' own points are
        /// CampusHub.Landmarks); its position in the world follows by <see cref="CampusGeo"/>. They are approximate: each is to be
        /// checked by standing at the landmark with the phone (the check-in screen shows the distance it measures).
        /// </summary>
        public static readonly IReadOnlyList<LandmarkPlace> Places = new[]
        {
            // The Alma Mater statue, on the steps of Low Library.
            At("alma_mater", 513, 566),
            // The Scholars' Lion, by Havemeyer Hall and the Dodge Fitness Center.
            At("columbia_lion", 456, 440),
            // The Columbia bookstore, in Lerner Hall on Broadway at 115th Street: the middle of the hall, since the store
            // is inside it (its statue stands outside, by South Field, some 50 m off and well within the indoor radius;
            // measured from the statue the circle would run into the Alma Mater's).
            At("book_keeper", 416.5, 764.5, indoors: true),
        };

        static LandmarkPlace At(string guardianId, double mapX, double mapY, bool indoors = false)
        {
            var (latitude, longitude) = CampusGeo.ToWorld(mapX, mapY);
            return new LandmarkPlace
            {
                GuardianId = guardianId, Region = "University Campus, New York", MapX = mapX, MapY = mapY, Latitude = latitude, Longitude = longitude, Indoors = indoors,
                RadiusMetres = indoors ? IndoorRadius : Radius, MaxAccuracyMetres = indoors ? IndoorMaxAccuracy : MaxAccuracy,
            };
        }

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

        /// <summary>The least distance an alert of place is set at: a phone does not watch a smaller circle reliably.</summary>
        public const double LeastAlertRadius = 100;

        /// <summary>
        /// What the phone should tell this player unasked [DECIDED 2026-12-03 by the student: a notice when a landmark
        /// that can be opened is near]: for a landmark whose dungeon a visit would open (never opened, or back after
        /// its week's rest), a notice on coming near it; for one resting after a win, a notice when its week is out.
        /// One whose dungeon is open already gets none.
        /// </summary>
        public static IReadOnlyList<LandmarkAlert> Alerts(PlayerProfile profile, DateTime utcNow)
        {
            var alerts = new List<LandmarkAlert>();
            foreach (var place in Places)
                switch (Progress.State(profile, place.GuardianId, utcNow))
                {
                    case DungeonState.Locked:
                    case DungeonState.Revisit:
                        alerts.Add(new LandmarkAlert { Place = place, WithinMetres = Math.Max(place.RadiusMetres, LeastAlertRadius) });
                        break;
                    case DungeonState.Resting when Progress.ReopensAt(profile, place.GuardianId) is DateTime reopens && reopens > utcNow:
                        alerts.Add(new LandmarkAlert { Place = place, AtUtc = reopens });
                        break;
                }
            return alerts;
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
