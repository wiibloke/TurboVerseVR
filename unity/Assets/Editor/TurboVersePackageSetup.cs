using System;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace TurboVerse.Editor
{
    public static class TurboVersePackageSetup
    {
        private static readonly string[] Packages =
        {
            "com.unity.xr.management@4.6.1",
            "com.unity.xr.openxr@1.19.1",
            "com.unity.xr.meta-openxr@2.7.1"
        };

        private static AddAndRemoveRequest request;
        private static double started;

        public static void Install()
        {
            started = EditorApplication.timeSinceStartup;
            request = Client.AddAndRemove(Packages);
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (request == null || !request.IsCompleted)
            {
                if (EditorApplication.timeSinceStartup - started > 300)
                {
                    Debug.LogError("Unity XR package installation timed out.");
                    EditorApplication.Exit(1);
                }
                return;
            }

            EditorApplication.update -= Poll;
            if (request.Status == StatusCode.Failure)
            {
                Debug.LogError(request.Error.message);
                EditorApplication.Exit(1);
                return;
            }

            AssetDatabase.Refresh();
            Debug.Log("TurboVerse XR packages installed.");
            EditorApplication.Exit(0);
        }
    }
}
