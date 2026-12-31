using System;
using UnityEngine;

namespace Galaxy
{
    public static class GalaxyLog
    {
        public static void Info(string message)
        {
            Debug.Log("[Galaxy] " + message);
        }

        public static void Warn(string message)
        {
            Debug.LogWarning("[Galaxy] " + message);
        }

        public static void Error(string message)
        {
            Debug.LogError("[Galaxy] " + message);
        }

        public static void Error(Exception exception)
        {
            Debug.LogError("[Galaxy] " + exception);
        }
    }
}
