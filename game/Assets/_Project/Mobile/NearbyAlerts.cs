using System;
using System.Collections;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using UnityEngine;
#if UNITY_IOS
using Unity.Notifications.iOS;
#endif

namespace TheArtifacts.Mobile
{
    /// <summary>
    /// The phone's notices while the app is shut (<see cref="LocationRules.Alerts"/>): one when the player comes near a
    /// landmark whose dungeon a visit would open, and one when a beaten Guardian's week of rest is out. They are local
    /// notifications handed to the phone, which watches the places and the clock itself: no server sends them, and
    /// the app need not be running. Set again whenever the profile changes; all taken back on signing out.
    /// On anything but an iPhone this does nothing.
    /// </summary>
    public static class NearbyAlerts
    {
        const string Prefix = "landmark.";

        static bool OnPhone => Application.platform == RuntimePlatform.IPhonePlayer;

        /// <summary>Asks the player, once, whether the app may show notices; the phone remembers the answer.</summary>
        public static IEnumerator Ask()
        {
#if UNITY_IOS
            if (!OnPhone) yield break;
            using (var request = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound, false))
            {
                while (!request.IsFinished) yield return null;
                Debug.Log($"alerts_permission granted={request.Granted} error={request.Error}");
            }
#else
            yield break;
#endif
        }

        /// <summary>Sets the notices this profile calls for, in place of whatever was set before.</summary>
        public static void Set(PlayerProfile profile, DateTime utcNow)
        {
#if UNITY_IOS
            if (!OnPhone) return;
            try
            {
                Clear();
                foreach (var alert in LocationRules.Alerts(profile, utcNow))
                {
                    var g = PrototypeContent.GuardianById(alert.Place.GuardianId);
                    var notice = new iOSNotification
                    {
                        Identifier = Prefix + alert.Place.GuardianId,
                        ThreadIdentifier = "landmarks",
                        ShowInForeground = false,
                    };
                    if (alert.AtUtc is DateTime at)
                    {
                        notice.Title = $"{g.Name} has returned";
                        notice.Body = $"Visit the {g.Landmark} again to reopen its dungeon.";
                        notice.Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = at - utcNow, Repeats = false };
                    }
                    else
                    {
                        notice.Title = $"The {g.Landmark} is near";
                        notice.Body = $"Check in to open {g.Name}'s dungeon.";
                        notice.Trigger = new iOSNotificationLocationTrigger
                        {
                            Latitude = alert.Place.Latitude,
                            Longitude = alert.Place.Longitude,
                            Radius = (float)alert.WithinMetres,
                            NotifyOnEntry = true,
                            NotifyOnExit = false,
                        };
                    }
                    iOSNotificationCenter.ScheduleNotification(notice);
                }
            }
            catch (Exception e) { Debug.LogWarning($"alerts_not_set: {e.Message}"); }
#endif
        }

        /// <summary>Takes back every notice that was set (the player signed out).</summary>
        public static void Clear()
        {
#if UNITY_IOS
            if (!OnPhone) return;
            try
            {
                foreach (var place in LocationRules.Places) iOSNotificationCenter.RemoveScheduledNotification(Prefix + place.GuardianId);
            }
            catch (Exception e) { Debug.LogWarning($"alerts_not_cleared: {e.Message}"); }
#endif
        }
    }
}
