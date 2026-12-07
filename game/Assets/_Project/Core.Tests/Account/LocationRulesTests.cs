using System;
using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;

namespace TheArtifacts.Core.Tests.Account
{
    public class LocationRulesTests
    {
        const string Lion = "columbia_lion", Bookstore = "book_keeper";
        static readonly DateTime Now = new DateTime(2026, 12, 3, 15, 0, 0, DateTimeKind.Utc);
        static LandmarkPlace Place(string id) => LocationRules.PlaceOf(id);

        /// <summary>A position this many metres due north of a landmark.</summary>
        static (double Lat, double Lon) North(string id, double metres) =>
            (Place(id).Latitude + metres / 111195.0, Place(id).Longitude);

        [Test]
        public void Distance_MatchesKnownLengths()
        {
            // One degree of latitude is about 111.2 km; a degree of longitude at 60° north is half of one at the equator.
            Assert.That(LocationRules.DistanceMetres(0, 0, 1, 0), Is.EqualTo(111195).Within(10));
            Assert.That(LocationRules.DistanceMetres(60, 0, 60, 1), Is.EqualTo(111195 * 0.5).Within(60));
            Assert.That(LocationRules.DistanceMetres(40.8, -73.96, 40.8, -73.96), Is.Zero);
        }

        [Test]
        public void EveryGuardianButTheBoss_HasALandmark()
        {
            foreach (var g in PrototypeContent.Guardians)
                Assert.That(Place(g.Id) != null, Is.EqualTo(!g.Boss), g.Id);
            Assert.That(LocationRules.Places.Select(p => p.GuardianId), Is.Unique);
        }

        [Test]
        public void Landmarks_DoNotOverlap()
        {
            foreach (var a in LocationRules.Places)
                foreach (var b in LocationRules.Places.Where(b => b != a))
                    Assert.That(LocationRules.DistanceMetres(a.Latitude, a.Longitude, b.Latitude, b.Longitude),
                        Is.GreaterThan(a.RadiusMetres + b.RadiusMetres), $"{a.GuardianId} and {b.GuardianId}");
        }

        [Test]
        public void Check_IsInRangeWithinTheRadius_AndTooFarBeyondIt()
        {
            var (lat, lon) = North(Lion, 45);
            Assert.That(LocationRules.Check(Lion, lat, lon, 10), Is.EqualTo(LocationResult.InRange));
            (lat, lon) = North(Lion, 55);
            Assert.That(LocationRules.Check(Lion, lat, lon, 10), Is.EqualTo(LocationResult.TooFar));
        }

        [Test]
        public void Check_RefusesAPoorOrMissingFix()
        {
            var p = Place(Lion);
            Assert.That(LocationRules.Check(Lion, p.Latitude, p.Longitude, 51), Is.EqualTo(LocationResult.PoorAccuracy));
            Assert.That(LocationRules.Check(Lion, p.Latitude, p.Longitude, -1), Is.EqualTo(LocationResult.PoorAccuracy));
            Assert.That(LocationRules.Check(Lion, p.Latitude, p.Longitude, double.NaN), Is.EqualTo(LocationResult.PoorAccuracy));
            Assert.That(LocationRules.Check(Lion, double.NaN, p.Longitude, 5), Is.EqualTo(LocationResult.PoorAccuracy));
        }

        [Test]
        public void AnIndoorLandmark_TakesAWiderRadiusAndAPoorerFix()
        {
            Assert.That(Place(Bookstore).Indoors, Is.True);
            var (lat, lon) = North(Bookstore, 110);
            Assert.That(LocationRules.Check(Bookstore, lat, lon, 90), Is.EqualTo(LocationResult.InRange));
            (lat, lon) = North(Bookstore, 130);
            Assert.That(LocationRules.Check(Bookstore, lat, lon, 90), Is.EqualTo(LocationResult.TooFar));
            Assert.That(LocationRules.Check(Bookstore, Place(Bookstore).Latitude, Place(Bookstore).Longitude, 101), Is.EqualTo(LocationResult.PoorAccuracy));
        }

        [Test]
        public void TheBoss_HasNoLandmarkToVisit()
        {
            var boss = PrototypeContent.Guardians.First(g => g.Boss).Id;
            Assert.That(LocationRules.Check(boss, 40.8078, -73.9621, 5), Is.EqualTo(LocationResult.NoLandmark));
        }

        [Test]
        public void Nearest_FindsTheLandmarkTheVisitorStandsBy()
        {
            var (lat, lon) = North(Lion, 20);
            var (place, metres) = LocationRules.Nearest(lat, lon);
            Assert.That(place.GuardianId, Is.EqualTo(Lion));
            Assert.That(metres, Is.EqualTo(20).Within(0.5));
        }

        [Test]
        public void CheckIn_AtTheLandmark_RecordsAGpsVisitAndOpensTheDungeon()
        {
            var profile = new PlayerProfile();
            var p = Place(Lion);

            var (where, visit) = LocationRules.CheckIn(profile, Lion, p.Latitude, p.Longitude, 8, Now);

            Assert.That(where, Is.EqualTo(LocationResult.InRange));
            Assert.That(visit, Is.EqualTo(CheckInResult.Unlocked));
            Assert.That(Progress.IsUnlocked(profile, Lion), Is.True);
            Assert.That(profile.Visits.Single().Source, Is.EqualTo("gps"));
        }

        [Test]
        public void CheckIn_AwayFromTheLandmark_ChangesNothing()
        {
            var profile = new PlayerProfile();
            var (lat, lon) = North(Lion, 300);

            var (where, visit) = LocationRules.CheckIn(profile, Lion, lat, lon, 8, Now);

            Assert.That(where, Is.EqualTo(LocationResult.TooFar));
            Assert.That(visit, Is.Null);
            Assert.That(profile.Visits, Is.Empty);
            Assert.That(Progress.IsUnlocked(profile, Lion), Is.False);
        }

        [Test]
        public void Alerts_AreOfPlaceForWhatAVisitWouldOpen_AndOfTimeForWhatRests()
        {
            var profile = new PlayerProfile();
            var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
            // Nothing opened yet: every landmark is worth a notice on coming near.
            var alerts = LocationRules.Alerts(profile, now);
            Assert.That(alerts.Count, Is.EqualTo(LocationRules.Places.Count));
            Assert.That(alerts.All(a => a.AtUtc == null && a.WithinMetres >= LocationRules.LeastAlertRadius && a.WithinMetres >= a.Place.RadiusMetres));

            // Open: no notice. Beaten: a notice when its week is out.
            Progress.CheckIn(profile, Lion, "gps", now);
            Assert.That(LocationRules.Alerts(profile, now).Any(a => a.Place.GuardianId == Lion), Is.False);
            Progress.RecordWin(profile, Lion, new Random(1), now);
            var resting = LocationRules.Alerts(profile, now.AddDays(1)).Single(a => a.Place.GuardianId == Lion);
            Assert.That(resting.AtUtc, Is.EqualTo(now + Progress.RevisitAfter));
            Assert.That(resting.WithinMetres, Is.Zero);

            // The week is out: a notice of place again.
            var back = LocationRules.Alerts(profile, now.AddDays(8)).Single(a => a.Place.GuardianId == Lion);
            Assert.That(back.AtUtc, Is.Null);
            Assert.That(back.WithinMetres, Is.GreaterThan(0));
        }
    }
}
