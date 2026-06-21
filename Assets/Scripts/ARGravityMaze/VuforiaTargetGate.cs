using System;
using System.Reflection;
using UnityEngine;
using Vuforia;

/// <summary>
/// 监听 Vuforia Image Target 是否被摄像头识别到。
/// </summary>
[DefaultExecutionOrder(-100)]
public class VuforiaTargetGate : MonoBehaviour
{
    public event Action TargetFound;
    public event Action TargetLost;

    public bool IsTargetVisible { get; private set; }

    private DefaultObserverEventHandler observerHandler;
    private ObserverBehaviour observerBehaviour;
    private bool listenersBound;

    private static readonly FieldInfo PreviewVisibleField = typeof(ObserverBehaviour).GetField(
        "PreviewVisible",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private void Awake()
    {
        observerHandler = GetComponent<DefaultObserverEventHandler>();
        observerBehaviour = GetComponent<ObserverBehaviour>();
    }

    private void OnEnable()
    {
        BindObserverListeners();
        RefreshTargetVisibility(false);
    }

    private void OnDisable()
    {
        UnbindObserverListeners();
    }

    private void Start()
    {
        RefreshTargetVisibility(false);
    }

    private void OnDestroy()
    {
        UnbindObserverListeners();
    }

    private void BindObserverListeners()
    {
        if (listenersBound || observerHandler == null)
            return;

        observerHandler.OnTargetFound.AddListener(HandleTargetFound);
        observerHandler.OnTargetLost.AddListener(HandleTargetLost);
        listenersBound = true;
    }

    private void UnbindObserverListeners()
    {
        if (!listenersBound || observerHandler == null)
            return;

        observerHandler.OnTargetFound.RemoveListener(HandleTargetFound);
        observerHandler.OnTargetLost.RemoveListener(HandleTargetLost);
        listenersBound = false;
    }

    public void RebindObserver()
    {
        UnbindObserverListeners();
        observerHandler = GetComponent<DefaultObserverEventHandler>();
        observerBehaviour = GetComponent<ObserverBehaviour>();
        listenersBound = false;
        BindObserverListeners();
    }

    public bool RefreshTargetVisibility(bool raiseEvents = true)
    {
        if (observerHandler == null)
            observerHandler = GetComponent<DefaultObserverEventHandler>();

        if (observerBehaviour == null)
            observerBehaviour = GetComponent<ObserverBehaviour>();

        if (observerHandler == null)
        {
            if (!IsTargetVisible)
            {
                IsTargetVisible = true;
                if (raiseEvents)
                    TargetFound?.Invoke();
            }

            return IsTargetVisible;
        }

        BindObserverListeners();

        bool nowVisible = IsObserverTrackedForGameplay();
        bool wasVisible = IsTargetVisible;
        IsTargetVisible = nowVisible;

        if (!raiseEvents)
            return nowVisible;

        if (nowVisible && !wasVisible)
        {
            HideTargetPreview();
            TargetFound?.Invoke();
        }
        else if (!nowVisible && wasVisible)
        {
            TargetLost?.Invoke();
        }

        return nowVisible;
    }

    /// <summary>
    /// 与 DefaultObserverEventHandler.ShouldBeRendered 逻辑保持一致。
    /// </summary>
    private bool IsObserverTrackedForGameplay()
    {
        if (observerBehaviour == null)
            return false;

        Status status = observerBehaviour.TargetStatus.Status;

        if (status == Status.TRACKED)
            return true;

        if (observerHandler == null)
            return status != Status.NO_POSE;

        DefaultObserverEventHandler.TrackingStatusFilter filter = observerHandler.StatusFilter;

        if (filter >= DefaultObserverEventHandler.TrackingStatusFilter.Tracked_ExtendedTracked
            && status == Status.EXTENDED_TRACKED)
            return true;

        if (filter >= DefaultObserverEventHandler.TrackingStatusFilter.Tracked_ExtendedTracked_Limited
            && status == Status.LIMITED)
            return true;

        return false;
    }

    private void HandleTargetFound()
    {
        if (IsTargetVisible)
            return;

        IsTargetVisible = true;
        HideTargetPreview();
        TargetFound?.Invoke();
    }

    private void HandleTargetLost()
    {
        if (!IsTargetVisible)
            return;

        IsTargetVisible = false;
        TargetLost?.Invoke();
    }

    private void HideTargetPreview()
    {
        if (observerBehaviour != null && PreviewVisibleField != null)
            PreviewVisibleField.SetValue(observerBehaviour, false);

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (MazeObserverEventHandler.IsProtectedContent(child.name))
                continue;

            Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
                renderer.enabled = false;
        }
    }

    public void EnsurePreviewHidden()
    {
        HideTargetPreview();
    }
}
