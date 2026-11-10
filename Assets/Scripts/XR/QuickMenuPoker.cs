using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Poke interaction for the quick menu: the right index fingertip (OpenXR poke pose) or, with controllers, the tip of the
/// right controller's pointing ray presses the menu's
/// selectables by pushing through them from the viewer's side. The right laser pointer is hidden while the fingertip is
/// near the menu.
/// </summary>
public class QuickMenuPoker : MonoBehaviour
{
    // Metres in front of the menu plane at which a button is hovered and armed for a press
    private const float HoverDepth = 0.04f;
    private const float ArmDepth = 0.015f;
    private const float PressDepth = 0.005f;

    // Metres behind the plane beyond which a push no longer counts, and extra margin around the menu for hiding the laser
    private const float MaxPushDepth = 0.05f;
    private const float LaserMargin = 0.05f;

    private GameObject _menu;
    private LaserPointer _laser;
    private Transform _trackingSpace;
    private Transform _head;
    private InputAction _pokePosition;
    private readonly HashSet<Selectable> _armed = new HashSet<Selectable>();
    private Selectable _hovered;

    public void Initialise(GameObject menu, LaserPointer rightLaser, Transform trackingSpace, Transform head)
    {
        _menu = menu;
        _laser = rightLaser;
        _trackingSpace = trackingSpace;
        _head = head;
    }

    private void OnEnable()
    {
        _pokePosition = new InputAction("pokePosition", InputActionType.Value, "<XRController>{RightHand}/pokePosition", expectedControlType: "Vector3");
        _pokePosition.Enable();
    }

    private void OnDisable()
    {
        _pokePosition?.Disable();
        _pokePosition?.Dispose();
        _pokePosition = null;
        SetPoking(false);
    }

    private void Update()
    {
        var handTracking = XRInput.IsHandTracked(1);
        if (_menu == null || !_menu.activeInHierarchy || _head == null
            || (handTracking ? _pokePosition.activeControl == null : _laser == null)
            || !XRInput.IsPointingAllowed(XRHandSource.RightHand))
        {
            _armed.Clear();
            _hovered = null;
            SetPoking(false);
            return;
        }

        // Controllers have no poke pose, so the tip of the right controller's pointing ray stands in for the fingertip
        var tip = handTracking ? _trackingSpace.TransformPoint(_pokePosition.ReadValue<Vector3>()) : _laser.transform.position;
        SetPoking(IsNearMenu(tip));

        Selectable hovered = null;
        foreach (var selectable in _menu.GetComponentsInChildren<Selectable>())
        {
            if (!selectable.IsActive() || !selectable.IsInteractable())
            {
                _armed.Remove(selectable);
                continue;
            }

            var rect = (RectTransform) selectable.transform;
            var depth = FrontDepth(rect, tip);
            var inside = rect.rect.Contains(rect.InverseTransformPoint(tip));

            if (!inside || depth > HoverDepth || depth < -MaxPushDepth)
            {
                _armed.Remove(selectable);
                continue;
            }

            hovered = selectable;
            if (depth > ArmDepth)
            {
                _armed.Add(selectable);
            }
            else if (depth <= PressDepth && _armed.Remove(selectable))
            {
                ExecuteEvents.Execute(selectable.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            }
        }

        if (hovered != null && hovered != _hovered)
        {
            hovered.Select();
        }

        _hovered = hovered;
    }

    // Distance of the tip in front of the rect's plane, in metres; positive on the side the viewer is on
    private float FrontDepth(RectTransform rect, Vector3 tip)
    {
        var side = Vector3.Dot(_head.position - rect.position, rect.forward) >= 0f ? 1f : -1f;
        return Vector3.Dot(tip - rect.position, rect.forward) * side;
    }

    private bool IsNearMenu(Vector3 tip)
    {
        var rect = (RectTransform) _menu.transform;
        var local = rect.InverseTransformPoint(tip);
        var scale = rect.lossyScale;
        var margin = new Vector2(LaserMargin / Mathf.Abs(scale.x), LaserMargin / Mathf.Abs(scale.y));
        var bounds = rect.rect;
        bounds.min -= margin;
        bounds.max += margin;
        return bounds.Contains(local) && FrontDepth(rect, tip) < HoverDepth + LaserMargin;
    }

    private void SetPoking(bool poking)
    {
        if (_laser != null)
        {
            _laser.PokeActive = poking;
        }
    }
}
