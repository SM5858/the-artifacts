using System;

namespace TheArtifacts.Core.Account
{
    /// <summary>
    /// Between a position in the world (latitude, longitude) and a point of the campus map the PC game is built on
    /// (CampusHub's map units: x grows toward Amsterdam Avenue, y grows downtown). The map is drawn square to
    /// Manhattan's street grid, so it is the world turned by the grid's bearing about one known point and scaled.
    /// The three numbers are read off maps and are approximate [2026-12-03]: they are to be corrected by standing at
    /// two landmarks with the phone. The landmarks' own positions (<see cref="LocationRules.Places"/>) are worked out
    /// from their map points by this, so the mobile map and the test of place always agree.
    /// </summary>
    public static class CampusGeo
    {
        /// <summary>The known point: the Alma Mater statue, on the map and in the world.</summary>
        public const double AnchorX = 513, AnchorY = 566, AnchorLatitude = 40.80781, AnchorLongitude = -73.96207;
        /// <summary>Which way the map's "up" (uptown, along Broadway) points, in degrees east of north.</summary>
        public const double GridBearing = 28.9;
        /// <summary>Real metres to one map unit (114th to 120th Street, about 465 m between building fronts, is 526 units).</summary>
        public const double MetresPerMapUnit = 0.9;
        /// <summary>The campus the map covers, in map units, with the pavements round it.</summary>
        public const double West = 360, East = 665, North = 266, South = 824;

        const double MetresPerDegree = 6371008.8 * Math.PI / 180.0, Rad = Math.PI / 180.0;

        /// <summary>The map point of a position in the world.</summary>
        public static (double X, double Y) ToMap(double latitude, double longitude)
        {
            var north = (latitude - AnchorLatitude) * MetresPerDegree;
            var east = (longitude - AnchorLongitude) * MetresPerDegree * Math.Cos(AnchorLatitude * Rad);
            double cos = Math.Cos(GridBearing * Rad), sin = Math.Sin(GridBearing * Rad);
            var uptown = north * cos + east * sin;
            var crosstown = east * cos - north * sin;
            return (AnchorX + crosstown / MetresPerMapUnit, AnchorY - uptown / MetresPerMapUnit);
        }

        /// <summary>The position in the world of a map point.</summary>
        public static (double Latitude, double Longitude) ToWorld(double x, double y)
        {
            var crosstown = (x - AnchorX) * MetresPerMapUnit;
            var uptown = (AnchorY - y) * MetresPerMapUnit;
            double cos = Math.Cos(GridBearing * Rad), sin = Math.Sin(GridBearing * Rad);
            var north = uptown * cos - crosstown * sin;
            var east = uptown * sin + crosstown * cos;
            return (AnchorLatitude + north / MetresPerDegree,
                AnchorLongitude + east / (MetresPerDegree * Math.Cos(AnchorLatitude * Rad)));
        }

        /// <summary>Is this map point on the campus the map covers?</summary>
        public static bool OnCampus(double x, double y) => x >= West && x <= East && y >= North && y <= South;
    }
}
