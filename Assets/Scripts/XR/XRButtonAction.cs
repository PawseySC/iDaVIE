/*
 * iDaVIE (immersive Data Visualisation Interactive Explorer)
 * Copyright (C) 2024 IDIA, INAF-OACT
 *
 * This file is part of the iDaVIE project.
 *
 * iDaVIE is free software: you can redistribute it and/or modify it under the terms 
 * of the GNU Lesser General Public License (LGPL) as published by the Free Software 
 * Foundation, either version 3 of the License, or (at your option) any later version.
 *
 * iDaVIE is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; 
 * without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR 
 * PURPOSE. See the GNU Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License along with 
 * iDaVIE in the LICENSE file. If not, see <https://www.gnu.org/licenses/>.
 *
 * Additional information and disclaimers regarding liability and third-party 
 * components can be found in the DISCLAIMER and NOTICE files included with this project.
 *
 */
using System;
using System.Collections.Generic;

/// <summary>
/// A boolean (button-like) VR input action, sampled once per frame from both controllers.
/// State is available per hand, or for <see cref="XRHandSource.Any"/> (pressed on either hand), and changes can be
/// observed through listeners.
/// </summary>
public class XRButtonAction
{
    public delegate void StateChangedHandler(XRButtonAction action, XRHandSource source, bool newState);

    public delegate void StateEdgeHandler(XRButtonAction action, XRHandSource source);

    private const int SourceCount = 3;

    private readonly Func<XRHandSource, bool, bool> _sampler;
    private readonly bool[] _state = new bool[SourceCount];
    private readonly bool[] _stateDown = new bool[SourceCount];
    private readonly bool[] _stateUp = new bool[SourceCount];
    private readonly List<StateChangedHandler>[] _changeListeners = NewListeners<StateChangedHandler>();
    private readonly List<StateEdgeHandler>[] _downListeners = NewListeners<StateEdgeHandler>();
    private readonly List<StateEdgeHandler>[] _upListeners = NewListeners<StateEdgeHandler>();

    public string Name { get; }

    /// <summary>Pressed on either hand.</summary>
    public bool state => _state[(int) XRHandSource.Any];

    /// <summary>Became pressed on either hand this frame.</summary>
    public bool stateDown => _stateDown[(int) XRHandSource.Any];

    /// <summary>Was released on both hands this frame.</summary>
    public bool stateUp => _stateUp[(int) XRHandSource.Any];

    /// <param name="name">Action name</param>
    /// <param name="sampler">Returns the new pressed state of a hand, given its previous state</param>
    public XRButtonAction(string name, Func<XRHandSource, bool, bool> sampler)
    {
        Name = name;
        _sampler = sampler;
    }

    public bool GetState(XRHandSource source) => _state[(int) source];

    public bool GetStateDown(XRHandSource source) => _stateDown[(int) source];

    public bool GetStateUp(XRHandSource source) => _stateUp[(int) source];

    public void AddOnChangeListener(StateChangedHandler listener, XRHandSource source) => _changeListeners[(int) source].Add(listener);

    public void RemoveOnChangeListener(StateChangedHandler listener, XRHandSource source) => _changeListeners[(int) source].Remove(listener);

    public void AddOnStateDownListener(StateEdgeHandler listener, XRHandSource source) => _downListeners[(int) source].Add(listener);

    public void RemoveOnStateDownListener(StateEdgeHandler listener, XRHandSource source) => _downListeners[(int) source].Remove(listener);

    public void AddOnStateUpListener(StateEdgeHandler listener, XRHandSource source) => _upListeners[(int) source].Add(listener);

    public void RemoveOnStateUpListener(StateEdgeHandler listener, XRHandSource source) => _upListeners[(int) source].Remove(listener);

    /// <summary>
    /// Samples both hands, updates the per-frame down/up flags and notifies listeners. Called once per frame by <see cref="XRInput"/>.
    /// </summary>
    internal void Poll()
    {
        Array.Clear(_stateDown, 0, SourceCount);
        Array.Clear(_stateUp, 0, SourceCount);

        var left = _sampler(XRHandSource.LeftHand, _state[(int) XRHandSource.LeftHand]);
        var right = _sampler(XRHandSource.RightHand, _state[(int) XRHandSource.RightHand]);

        // Compute all transitions before notifying, so listeners always see a consistent state for every source
        var newStates = new[] {left || right, left, right};
        var changed = new bool[SourceCount];
        for (var i = 0; i < SourceCount; i++)
        {
            changed[i] = newStates[i] != _state[i];
            if (changed[i])
            {
                _stateDown[i] = newStates[i];
                _stateUp[i] = !newStates[i];
                _state[i] = newStates[i];
            }
        }

        for (var i = 0; i < SourceCount; i++)
        {
            if (changed[i])
            {
                Notify((XRHandSource) i);
            }
        }
    }

    private void Notify(XRHandSource source)
    {
        var index = (int) source;
        var newState = _state[index];

        // Iterate over copies so listeners can unsubscribe while being notified
        foreach (var listener in _changeListeners[index].ToArray())
        {
            listener(this, source, newState);
        }

        foreach (var listener in (newState ? _downListeners : _upListeners)[index].ToArray())
        {
            listener(this, source);
        }
    }

    private static List<T>[] NewListeners<T>()
    {
        var listeners = new List<T>[SourceCount];
        for (var i = 0; i < SourceCount; i++)
        {
            listeners[i] = new List<T>();
        }

        return listeners;
    }
}
