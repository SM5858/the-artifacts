using System;
using TheArtifacts.Core.Account;
using UnityEngine;

namespace TheArtifacts.Mobile
{
    /// <summary>One reading of where the phone is.</summary>
    public readonly struct LocationFix
    {
        public readonly double Latitude, Longitude;
        /// <summary>How uncertain the reading is, in metres.</summary>
        public readonly double Accuracy;
        public LocationFix(double latitude, double longitude, double accuracy) { Latitude = latitude; Longitude = longitude; Accuracy = accuracy; }
    }

    /// <summary>Where the check-in learns the phone's position: the device, or a stand-in while developing.</summary>
    public interface ILocationSource
    {
        /// <summary>The latest reading, or null while there is none.</summary>
        LocationFix? Fix { get; }
        /// <summary>What to tell the player while there is no reading (asking, switched off, failed); null when there is one.</summary>
        string Status { get; }
        void Start();
        void Stop();
    }

    /// <summary>The phone's own location service.</summary>
    public sealed class DeviceLocation : ILocationSource
    {
        string _error;

        public void Start()
        {
            _error = null;
            try
            {
                // The most exact reading the phone gives, renewed every few metres walked.
                if (Input.location.status == LocationServiceStatus.Stopped || Input.location.status == LocationServiceStatus.Failed)
                    Input.location.Start(5f, 3f);
            }
            catch (Exception e) { _error = e.Message; }
        }

        public void Stop()
        {
            try { Input.location.Stop(); }
            catch (Exception e) { _error = e.Message; }
        }

        public LocationFix? Fix
        {
            get
            {
                try
                {
                    if (Input.location.status != LocationServiceStatus.Running) return null;
                    var d = Input.location.lastData;
                    return new LocationFix(d.latitude, d.longitude, d.horizontalAccuracy);
                }
                catch (Exception e) { _error = e.Message; return null; }
            }
        }

        public string Status
        {
            get
            {
                if (_error != null) return "Location is not available: " + _error;
                try
                {
                    if (!Input.location.isEnabledByUser) return "Location is switched off for this app. Allow it in Settings to check in.";
                    return Input.location.status switch
                    {
                        LocationServiceStatus.Running => null,
                        LocationServiceStatus.Initializing => "Finding where you are…",
                        LocationServiceStatus.Failed => "Your position could not be found. Step outside and try again.",
                        _ => "Location is not started.",
                    };
                }
                catch (Exception e) { return "Location is not available: " + e.Message; }
            }
        }
    }

    /// <summary>
    /// A stand-in position for the editor and development builds: at a landmark, a little way off it, or far away.
    /// A check-in made with it is recorded like any other, so it is offered only where <see cref="Debug.isDebugBuild"/>.
    /// </summary>
    public sealed class TestLocation : ILocationSource
    {
        LocationFix? _fix;
        float _tourStart = -1f;
        /// <summary>The walk, in campus map units: in at the main gate, along College Walk, up Low Plaza to the Alma Mater.</summary>
        static readonly (double x, double y)[] Route = { (402, 629.5), (512, 629.5), (512, 600), (513, 580) };
        /// <summary>Map units a second: a brisk run, so the walk can be watched through.</summary>
        const double TourSpeed = 6;

        public LocationFix? Fix => _tourStart < 0f ? _fix : OnTour(Time.realtimeSinceStartup - _tourStart);
        public string Status => Fix == null ? "No test position." : null;
        public string Label { get; private set; } = "none";
        public void Start() { }
        public void Stop() { }

        /// <summary>Stands <paramref name="metresNorth"/> metres north of a Guardian's landmark.</summary>
        public void StandAt(string guardianId, double metresNorth, double accuracy = 8)
        {
            var place = LocationRules.PlaceOf(guardianId);
            if (place == null) return;
            _tourStart = -1f;
            _fix = new LocationFix(place.Latitude + metresNorth / 111195.0, place.Longitude, accuracy);
            var name = System.Linq.Enumerable.FirstOrDefault(TheArtifacts.Core.Combat.PrototypeContent.Guardians, g => g.Id == guardianId)?.Landmark ?? guardianId;
            Label = metresNorth == 0 ? $"at the {name}" : $"{metresNorth:0} m north of the {name}";
        }

        /// <summary>Walks the route, there and back, from now on.</summary>
        public void Tour()
        {
            _tourStart = Time.realtimeSinceStartup;
            Label = "walking the main walk";
        }

        static LocationFix OnTour(double seconds)
        {
            double total = 0;
            for (var i = 1; i < Route.Length; i++) total += Length(i);
            var along = seconds * TourSpeed % (2 * total);
            if (along > total) along = 2 * total - along;
            var (x, y) = Route[Route.Length - 1];
            for (var i = 1; i < Route.Length; i++)
            {
                var leg = Length(i);
                if (along <= leg)
                {
                    var f = along / leg;
                    x = Route[i - 1].x + (Route[i].x - Route[i - 1].x) * f;
                    y = Route[i - 1].y + (Route[i].y - Route[i - 1].y) * f;
                    break;
                }
                along -= leg;
            }
            var (latitude, longitude) = CampusGeo.ToWorld(x, y);
            return new LocationFix(latitude, longitude, 6);
        }

        static double Length(int i) => Math.Sqrt(Math.Pow(Route[i].x - Route[i - 1].x, 2) + Math.Pow(Route[i].y - Route[i - 1].y, 2));
    }
}
