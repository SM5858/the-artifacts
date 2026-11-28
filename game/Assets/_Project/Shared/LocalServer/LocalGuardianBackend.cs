using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TheArtifacts.Core.Guardian;
using UnityEngine;
using UnityEngine.Networking;

namespace TheArtifacts.LocalServer
{
    /// <summary>
    /// Calls the local stand-in for the Cloud Code function (<c>dotnet run --project tools/LiveEval -- serve</c>,
    /// server/README.md) at <see cref="Url"/>. Registered only in the Editor or a development build, and only when no
    /// other live backend (Cloud Code) is registered. If the server is not running the request fails, and
    /// <see cref="GuardianClient"/> uses the local default Guardian and flags the session, as for any server error.
    /// </summary>
    public sealed class LocalGuardianBackend : IGuardianBackend
    {
        public const string Url = "http://127.0.0.1:8787/configure";

        /// <summary>Seconds before UnityWebRequest gives up; GuardianClient's own 3.5 s timeout normally comes first.</summary>
        const int RequestTimeoutSeconds = 5;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            // Cloud Code, when installed, registers at the same point and always wins: it overwrites this one,
            // or this one sees it already set.
            if (Shared.GuardianBackends.Live != null) return;
            Shared.GuardianBackends.Live = new LocalGuardianBackend();
            Debug.Log($"Guardian: using the local stand-in server at {Url} (start it with: dotnet run --project tools/LiveEval -- serve).");
        }
#endif

        /// <summary>Must be called on the main thread (UnityWebRequest); completes when the request does.</summary>
        public Task<GuardianDecision> ConfigureAsync(GuardianCall call, CancellationToken cancellationToken)
        {
            if (call == null) throw new ArgumentNullException(nameof(call));
            var tcs = new TaskCompletionSource<GuardianDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (cancellationToken.IsCancellationRequested)
            {
                tcs.TrySetCanceled(cancellationToken);
                return tcs.Task;
            }

            var request = new UnityWebRequest(Url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(GuardianDecisionJson.WriteCall(call)))
                {
                    contentType = "application/json",  // the server refuses anything else
                },
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = RequestTimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json");

            // Abort() is main-thread only and the token may fire on a worker thread, so a cancelled call only
            // completes the task; the request finishes (or times out) on its own and is disposed then.
            var registration = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));

            var operation = request.SendWebRequest();
            operation.completed += _ =>
            {
                registration.Dispose();
                try
                {
                    if (request.result != UnityWebRequest.Result.Success)
                        tcs.TrySetException(new InvalidOperationException(
                            $"Local Guardian server: {request.result} {request.responseCode} {request.error}"));
                    else
                        tcs.TrySetResult(GuardianDecisionJson.ReadDecision(request.downloadHandler.text));
                }
                catch (Exception e)
                {
                    tcs.TrySetException(e);
                }
                finally
                {
                    request.Dispose();
                }
            };
            return tcs.Task;
        }
    }
}
