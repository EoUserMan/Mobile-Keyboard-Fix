using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class MobileKeyboardFixPlugin : BasePlugin
{
    public const string PluginGuid = "com.eouser.mobilekeyboardfix";
    public const string PluginName = "Mobile Keyboard Fix";
    public const string PluginVersion = "0.1.0";

    private Harmony _harmony;
    private static MobileKeyboardFixPlugin _instance;
    private static float _nextDeviceScan;
    private static float _nextInputLog;
    private static bool _hasPhysicalKeyboard;
    private static bool _hasPhysicalMouse;
    private static bool _discoveryStarted;
    private static string _lastInput = "Aguardando entrada";

    public override void Load()
    {
        _instance = this;
        _harmony = new Harmony(PluginGuid);

        try
        {
            var hudType = AccessTools.TypeByName("HudManager");
            var update = hudType == null ? null : AccessTools.Method(hudType, "Update");
            if (update == null)
            {
                Log.LogWarning("[MobileKeyboardFix] HudManager.Update was not found. Device polling will use the fallback hook if available.");
            }
            else
            {
                var postfix = AccessTools.Method(typeof(MobileKeyboardFixPlugin), nameof(HudUpdatePostfix));
                _harmony.Patch(update, postfix: new HarmonyMethod(postfix));
                Log.LogInfo("[MobileKeyboardFix] Input monitor hook installed.");
            }

            var onGui = hudType == null ? null : AccessTools.Method(hudType, "OnGUI");
            if (onGui != null)
            {
                var guiPostfix = AccessTools.Method(typeof(MobileKeyboardFixPlugin), nameof(HudOnGUIPostfix));
                _harmony.Patch(onGui, postfix: new HarmonyMethod(guiPostfix));
                Log.LogInfo("[MobileKeyboardFix] On-screen diagnostics installed.");
            }
            else
            {
                Log.LogWarning("[MobileKeyboardFix] HudManager.OnGUI was not found; overlay unavailable.");
            }
        }
        catch (Exception ex)
        {
            Log.LogError("[MobileKeyboardFix] Could not install input monitor: " + ex);
        }

        Log.LogInfo("[MobileKeyboardFix] Loaded. Waiting for physical keyboard or mouse.");
    }

    private static void HudUpdatePostfix()
    {
        try
        {
            float now = Time.unscaledTime;
            if (!_discoveryStarted)
            {
                _discoveryStarted = true;
                InputModeDiagnostics.Scan(_instance.Log);
            }
            if (now >= _nextDeviceScan)
            {
                _nextDeviceScan = now + 1.5f;
                ScanDevices();
            }

            if (_hasPhysicalKeyboard || _hasPhysicalMouse)
                MonitorInput(now);
        }
        catch (Exception ex)
        {
            _instance?.Log.LogWarning("[MobileKeyboardFix] Update error: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static void ScanDevices()
    {
        bool keyboard = AndroidInputDevices.HasPhysicalKeyboard();
        bool mouse = AndroidInputDevices.HasPhysicalMouse();

        if (keyboard != _hasPhysicalKeyboard)
        {
            _hasPhysicalKeyboard = keyboard;
            _instance?.Log.LogInfo(keyboard
                ? "[MobileKeyboardFix] Physical keyboard connected."
                : "[MobileKeyboardFix] Physical keyboard disconnected.");
        }

        if (mouse != _hasPhysicalMouse)
        {
            _hasPhysicalMouse = mouse;
            _instance?.Log.LogInfo(mouse
                ? "[MobileKeyboardFix] Physical mouse connected."
                : "[MobileKeyboardFix] Physical mouse disconnected.");
        }
    }

    private static void MonitorInput(float now)
    {
        if (now < _nextInputLog)
            return;

        if (_hasPhysicalKeyboard)
        {
            string key = ReadPressedKey();
            if (!string.IsNullOrEmpty(key))
            {
                _nextInputLog = now + 0.12f;
                _lastInput = "Tecla: " + key;
                _instance?.Log.LogInfo("[MobileKeyboardFix] Key: " + key);
            }
        }

        if (_hasPhysicalMouse)
        {
            if (Input.GetMouseButtonDown(0))
            {
                _nextInputLog = now + 0.12f;
                _lastInput = "Mouse: clique esquerdo";
                _instance?.Log.LogInfo("[MobileKeyboardFix] Mouse: left click");
            }
            else if (Input.GetMouseButtonDown(1))
            {
                _nextInputLog = now + 0.12f;
                _lastInput = "Mouse: clique direito";
                _instance?.Log.LogInfo("[MobileKeyboardFix] Mouse: right click");
            }
            else if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
            {
                _nextInputLog = now + 0.12f;
                _lastInput = "Mouse: scroll " + Input.mouseScrollDelta.y;
                _instance?.Log.LogInfo("[MobileKeyboardFix] Mouse: scroll " + Input.mouseScrollDelta.y);
            }
        }
    }

    private static void HudOnGUIPostfix()
    {
        if (Event.current == null || Event.current.type != EventType.Repaint)
            return;

        GUI.depth = 0;
        GUI.Box(new Rect(12f, 12f, 300f, 104f), "Mobile Keyboard Fix");
        GUI.Label(new Rect(22f, 38f, 280f, 20f),
            "Teclado: " + (_hasPhysicalKeyboard ? "CONECTADO" : "não detectado"));
        GUI.Label(new Rect(22f, 58f, 280f, 20f),
            "Mouse: " + (_hasPhysicalMouse ? "CONECTADO" : "não detectado"));
        GUI.Label(new Rect(22f, 78f, 280f, 20f), _lastInput);
    }

    private static string ReadPressedKey()
    {
        KeyCode[] keys =
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape,
            KeyCode.Backspace, KeyCode.Tab, KeyCode.Space,
            KeyCode.LeftShift, KeyCode.RightShift
        };

        foreach (KeyCode key in keys)
        {
            if (Input.GetKeyDown(key))
                return key.ToString();
        }

        return null;
    }

    public override bool Unload()
    {
        _harmony?.UnpatchSelf();
        _hasPhysicalKeyboard = false;
        _hasPhysicalMouse = false;
        _discoveryStarted = false;
        Log.LogInfo("[MobileKeyboardFix] Unloaded.");
        return true;
    }
}
