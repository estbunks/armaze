using UnityEngine;
using Vuforia;

/// <summary>
/// 自定义 Vuforia 目标图事件处理：只隐藏 Vuforia 预览平面，
/// 不再禁用 MazeRoot / Ball 的 Renderer 与 Collider（原版 DefaultObserverEventHandler 会导致小球无法滚动）。
/// </summary>
public class MazeObserverEventHandler : DefaultObserverEventHandler
{
    private static readonly string[] ProtectedChildNames = { "MazeRoot", "Ball" };

    protected override void OnTrackingFound()
    {
        HideVuforiaPreviewOnly();
        OnTargetFound?.Invoke();
    }

    protected override void OnTrackingLost()
    {
        OnTargetLost?.Invoke();
        // 不调用 base / SetComponentsEnabled(false)，避免禁用迷宫与小球碰撞体
    }

    protected override void HandleTargetStatusChanged(Status previousStatus, Status newStatus)
    {
        bool wasVisible = ShouldBeRendered(previousStatus);
        bool isVisible = ShouldBeRendered(newStatus);

        if (wasVisible != isVisible)
        {
            if (isVisible)
                OnTrackingFound();
            else
                OnTrackingLost();
        }

        mCallbackReceivedOnce = true;
    }

    private void HideVuforiaPreviewOnly()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (IsProtectedContent(child.name))
                continue;

            Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
                renderer.enabled = false;
        }
    }

    internal static bool IsProtectedContent(string childName)
    {
        for (int i = 0; i < ProtectedChildNames.Length; i++)
        {
            if (childName == ProtectedChildNames[i])
                return true;
        }

        return false;
    }
}
