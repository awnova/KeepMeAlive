//====================[ Imports ]====================
using EFT.CameraControl;
using System.Text.Json;
using SPTushonka.Common.Http;
using UnityEngine;

namespace KeepMeAlive.Utilities
{
    //====================[ ModUtils ]====================
    // Generic utilities (HTTP routes, main camera lookup) that do not
    // belong to a specific gameplay domain such as PlayerUtils, InventoryUtils, or HealthUtils.
    internal static class ModUtils
    {
        //====================[ Network / HTTP ]====================
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private class SptEnvelope<T>
        {
            public T data { get; set; }
        }

        // Blocking HTTP call - keep it off the Unity main thread during play (RevivalAuthority runs it on a background
        // queue). The one main-thread caller is SyncedServerConfigStore: at plugin load, and at raid start only when
        // that first fetch failed.
        // Returns the server response and propagates transport or parsing exceptions to the caller.
        public static T ServerRoute<T>(string url, object data = default)
        {
            string jsonReq = JsonSerializer.Serialize(data, JsonOptions);
            string jsonRes = RequestHandler.PostJson(url, jsonReq);

            var envelope = JsonSerializer.Deserialize<SptEnvelope<T>>(jsonRes, JsonOptions);
            if (envelope != null && envelope.data != null)
            {
                return envelope.data;
            }

            // Fallback: response was already unwrapped (plain JSON).
            return JsonSerializer.Deserialize<T>(jsonRes, JsonOptions);
        }

        //====================[ Camera ]====================
        public static bool TryGetMainCamera(out Camera camera)
        {
            if (CameraManager.Exist)
            {
                camera = CameraManager.Instance.Camera;
                return camera != null;
            }

            camera = null;
            return false;
        }
    }
}
