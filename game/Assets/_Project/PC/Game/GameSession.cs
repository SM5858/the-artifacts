using System.Linq;
using System.Threading.Tasks;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Guardian;
using TheArtifacts.Shared;
using UnityEngine;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// What lives for the whole PC session, across scene reloads: the signed-in account and its profile, the Guardian
    /// client (whose session flag must survive a reload).
    /// </summary>
    public static class GameSession
    {
        public static IAccountService Account { get; private set; }
        public static PlayerProfile Profile { get; private set; }
        /// <summary>The last save error, shown until the next save succeeds; null when saved.</summary>
        public static string SaveError { get; private set; }

        static GuardianClient _guardian;
        public static GuardianClient Guardian => _guardian ??= new GuardianClient(GuardianBackends.Live);

        public static bool SignedIn => Account != null && Profile != null;

        public static async Task SignInAsync(IAccountService account, string username, string password, bool create)
        {
            if (create) await account.SignUpAsync(username, password);
            else await account.SignInAsync(username, password);
            Profile = await account.LoadProfileAsync();
            Account = account;
            // (| not ||: both run.) A save from before the boss existed may already have beaten the other Guardians.
            if (Progress.GrantStarterGear(Profile) | Progress.OpenBoss(Profile)) await SaveAsync();
            // Logged so a check-in that never reached the PC (GDD 7, handoff failure) can be found.
            Debug.Log($"profile_loaded user={account.Username} online={account.IsOnline} " +
                      $"unlocked=[{string.Join(",", Profile.UnlockedGuardians)}] visits={Profile.Visits.Count} " +
                      $"artifacts=[{string.Join(",", Profile.Artifacts.Select(a => $"{a.Id}x{a.Count}"))}]");
        }

        /// <summary>The save now on its way (never faulted), and how many saves this session has begun.</summary>
        static Task _saving = Task.CompletedTask;
        static int _saves;

        /// <summary>
        /// Loads the profile again from the account: what the other device has written since (a check-in on the phone,
        /// a win on the PC). Throws <see cref="AccountException"/> when it cannot be reached; the profile is then kept.
        /// It never undoes what this device has done: a save on its way is waited for first, and when this device
        /// saves again (or signs out) while the load is on its way, what was loaded is dropped.
        /// </summary>
        /// <returns>Whether the profile was replaced by what was loaded.</returns>
        public static async Task<bool> ReloadAsync()
        {
            if (!SignedIn) return false;
            var account = Account;
            await _saving;
            var saves = _saves;
            var loaded = await account.LoadProfileAsync();
            if (Account != account || saves != _saves) return false;
            Profile = loaded;
            return true;
        }

        public static void SignOut()
        {
            Account?.SignOut();
            Account = null;
            Profile = null;
        }

        /// <summary>Saves the profile; a failure is kept in <see cref="SaveError"/> and retried on the next save.</summary>
        public static Task SaveAsync()
        {
            if (!SignedIn) return Task.CompletedTask;
            _saves++;
            return _saving = Save();
        }

        static async Task Save()
        {
            try
            {
                await Account.SaveProfileAsync(Profile);
                SaveError = null;
            }
            catch (System.Exception e)
            {
                SaveError = e.Message;
                Debug.LogWarning($"profile_save_failed user={Account.Username}: {e.Message}");
            }
        }
    }
}
