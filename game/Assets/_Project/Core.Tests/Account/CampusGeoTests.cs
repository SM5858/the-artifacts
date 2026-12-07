using NUnit.Framework;
using TheArtifacts.Core.Account;

namespace TheArtifacts.Core.Tests.Account
{
    public class CampusGeoTests
    {
        [Test]
        public void The_anchor_is_the_same_point_on_the_map_and_in_the_world()
        {
            var (x, y) = CampusGeo.ToMap(CampusGeo.AnchorLatitude, CampusGeo.AnchorLongitude);
            Assert.That(x, Is.EqualTo(CampusGeo.AnchorX).Within(1e-6));
            Assert.That(y, Is.EqualTo(CampusGeo.AnchorY).Within(1e-6));
        }

        [Test]
        public void A_map_point_goes_to_the_world_and_comes_back()
        {
            var (latitude, longitude) = CampusGeo.ToWorld(396, 629.5);
            var (x, y) = CampusGeo.ToMap(latitude, longitude);
            Assert.That(x, Is.EqualTo(396).Within(1e-4));
            Assert.That(y, Is.EqualTo(629.5).Within(1e-4));
        }

        [Test]
        public void Map_units_are_the_scale_in_real_metres_whichever_way_they_run()
        {
            var a = CampusGeo.ToWorld(400, 600);
            var up = CampusGeo.ToWorld(400, 500);
            var across = CampusGeo.ToWorld(500, 600);
            Assert.That(LocationRules.DistanceMetres(a.Latitude, a.Longitude, up.Latitude, up.Longitude), Is.EqualTo(100 * CampusGeo.MetresPerMapUnit).Within(0.2));
            Assert.That(LocationRules.DistanceMetres(a.Latitude, a.Longitude, across.Latitude, across.Longitude), Is.EqualTo(100 * CampusGeo.MetresPerMapUnit).Within(0.2));
        }

        [Test]
        public void Up_the_map_is_uptown_north_and_a_little_east()
        {
            var a = CampusGeo.ToWorld(500, 600);
            var up = CampusGeo.ToWorld(500, 500);
            Assert.That(up.Latitude, Is.GreaterThan(a.Latitude));
            Assert.That(up.Longitude, Is.GreaterThan(a.Longitude));
            // Toward Amsterdam Avenue is east and a little south.
            var east = CampusGeo.ToWorld(600, 600);
            Assert.That(east.Longitude, Is.GreaterThan(a.Longitude));
            Assert.That(east.Latitude, Is.LessThan(a.Latitude));
        }

        [Test]
        public void Each_landmark_is_where_its_map_point_is_and_on_campus()
        {
            foreach (var place in LocationRules.Places)
            {
                var (x, y) = CampusGeo.ToMap(place.Latitude, place.Longitude);
                Assert.That(x, Is.EqualTo(place.MapX).Within(1e-4), place.GuardianId);
                Assert.That(y, Is.EqualTo(place.MapY).Within(1e-4), place.GuardianId);
                Assert.That(CampusGeo.OnCampus(x, y), Is.True, place.GuardianId);
            }
        }

        [Test]
        public void A_place_a_few_kilometres_off_is_not_on_campus()
        {
            var (x, y) = CampusGeo.ToMap(CampusGeo.AnchorLatitude - 0.03, CampusGeo.AnchorLongitude);
            Assert.That(CampusGeo.OnCampus(x, y), Is.False);
        }
    }
}
