using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Calls 'Clicked' when this UI object is clicked (added by code where a click is needed, e.g. equipment slots).</summary>
public class ClickRelay : MonoBehaviour, IPointerClickHandler
{
    public event Action Clicked;
    public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
}
