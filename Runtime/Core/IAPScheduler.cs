using System;
using System.Collections;
using UnityEngine;

namespace TNGame.IAP
{
    /// <summary>
    /// Runs delayed work on the Unity main thread. (Chạy tác vụ trễ trên main thread của Unity.)
    /// </summary>
    public interface IIAPScheduler
    {
        /// <summary>Run <paramref name="action"/> after a delay (0 = next frame). (Chạy sau một khoảng trễ.)</summary>
        void Schedule(float delaySeconds, Action action);

        /// <summary>Run <paramref name="onTimeout"/> if nothing else finished first. (Hẹn giờ timeout.)</summary>
        void ScheduleTimeout(float seconds, Action onTimeout);
    }

    /// <summary>
    /// Runs everything synchronously and never fires timeouts. Used by Edit Mode tests.
    /// (Chạy đồng bộ, không bao giờ timeout. Dùng cho test Edit Mode.)
    /// </summary>
    public sealed class ImmediateScheduler : IIAPScheduler
    {
        public void Schedule(float delaySeconds, Action action)
        {
            action?.Invoke();
        }

        public void ScheduleTimeout(float seconds, Action onTimeout)
        {
        }
    }

    /// <summary>Hidden, persistent MonoBehaviour that runs coroutines. (MonoBehaviour ẩn chạy coroutine.)</summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class IAPRunner : MonoBehaviour, IIAPScheduler
    {
        private static IAPRunner s_instance;

        /// <summary>Lazily created runner (play mode only). (Runner được tạo khi cần, chỉ ở play mode.)</summary>
        public static IAPRunner Instance
        {
            get
            {
                if (s_instance != null) return s_instance;
                var go = new GameObject("[TNGame.IAP]");
                if (Application.isPlaying) DontDestroyOnLoad(go);
                s_instance = go.AddComponent<IAPRunner>();
                return s_instance;
            }
        }

        public void Schedule(float delaySeconds, Action action)
        {
            if (action == null) return;
            StartCoroutine(Run(delaySeconds, action));
        }

        public void ScheduleTimeout(float seconds, Action onTimeout)
        {
            Schedule(Mathf.Max(0f, seconds), onTimeout);
        }

        private static IEnumerator Run(float delaySeconds, Action action)
        {
            if (delaySeconds > 0f) yield return new WaitForSecondsRealtime(delaySeconds);
            else yield return null;

            try
            {
                action();
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "scheduled");
            }
        }

        /// <summary>Raised when the app returns to the foreground. (Khi app quay lại foreground.)</summary>
        public static event Action Resumed;

        private void OnApplicationPause(bool paused)
        {
            if (paused) return;
            try
            {
                Resumed?.Invoke();
            }
            catch (Exception e)
            {
                IAPLog.Exception(e, "Resumed");
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
        }
    }
}
