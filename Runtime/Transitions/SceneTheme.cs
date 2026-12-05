using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RiseOn.Scene {
    internal static class SceneTheme {
        [DllImport("advapi32.dll", EntryPoint = "RegGetValueW", CharSet = CharSet.Unicode)]
        private static extern int ReadRegistry(IntPtr key, string path, string value, uint flags, IntPtr type, out int data, ref uint size);
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] private static extern bool RiseOnSceneIsDark();
#endif
        internal static bool IsDark => Read(Application.platform);
        internal static bool Read(RuntimePlatform platform) {
            switch (platform) {
#if UNITY_EDITOR
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.LinuxEditor:
                    return UnityEditor.EditorGUIUtility.isProSkin;
#endif
                case RuntimePlatform.Android:
                    using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                    using (var configuration = resources.Call<AndroidJavaObject>("getConfiguration"))
                        return (configuration.Get<int>("uiMode") & 0x30) is 0x20;
#if UNITY_IOS && !UNITY_EDITOR
                case RuntimePlatform.IPhonePlayer:
                    return RiseOnSceneIsDark();
#endif
                case RuntimePlatform.WindowsPlayer:
                    uint size = 4;
                    var error = ReadRegistry(new IntPtr(unchecked((int)0x80000001)), @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0x10, IntPtr.Zero, out var light, ref size);
                    // Windows uses light mode until an app appearance preference is set.
                    if (error is 2) return false;
                    if (error is not 0) throw new Win32Exception(error);
                    return light is 0;
                default:
                    throw new ArgumentOutOfRangeException(nameof(platform), platform, "Scene default status cannot read appearance on this platform. Assign a custom Status View Prefab.");
            }
        }
    }
}