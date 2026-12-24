using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class MobileKeyboardFixPlugin : BasePlugin
{
    public const string PluginGuid = "com.eouser.mobilekeyboardfix";
    public const string PluginName = "Mobile Keyboard Fix";
    public const string PluginVersion = "0.3.0";

    private Harmony _harmony;
    private static MobileKeyboardFixPlugin _instance;
    private static float _nextDeviceScan;
    private static bool _hasPhysicalKeyboard;
    private static bool _hasPhysicalMouse;
    private static bool _discoveryStarted;
    private static string _lastInput = "Aguardando teclado/mouse";
    private static string _heldKeys = "nenhuma";
    private static readonly KeyCode[] AllKeys = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>()
        .Where(k => k != KeyCode.None).ToArray();
    private static readonly HashSet<KeyCode> HeldKeys = new HashSet<KeyCode>();
    private static Vector2 _keyboardMove;
    private static bool _keyboardWasMoving;
    private static Vector3 _lastMousePosition;
    private static float _lastMouseMoveAt;
    private static int _movementHookCalls;
    private static bool _movementHookInstalled;

    public override void Load()
    {
        _instance = this;
        _harmony = new Harmony(PluginGuid);

        try
        {
            var hudType = AccessTools.TypeByName("HudManager");
            var update = hudType == null ? null : AccessTools.Method(hudType, "Update");
            if (update != null)
                _harmony.Patch(update, postfix: new HarmonyMethod(AccessTools.Method(typeof(MobileKeyboardFixPlugin), nameof(HudUpdatePostfix))));
            else
                Log.LogWarning("[MobileKeyboardFix] HudManager.Update not found.");

            var onGui = hudType == null ? null : AccessTools.Method(hudType, "OnGUI");
            if (onGui != null)
                _harmony.Patch(onGui, postfix: new HarmonyMethod(AccessTools.Method(typeof(MobileKeyboardFixPlugin), nameof(HudOnGUIPostfix))));

            // Movement hook temporarily disabled: the first runtime test crashed when entering a room.
        }
        catch (Exception ex)
        {
            Log.LogError("[MobileKeyboardFix] Hook installation failed: " + ex);
        }

        Log.LogInfo("[MobileKeyboardFix] Loaded. Keyboard/mouse diagnostics enabled; movement hook temporarily disabled for stability.");
    }

    private static void InstallMovementMapping()
    {
        Type physicsType = AccessTools.TypeByName("PlayerPhysics");
        if (physicsType == null)
        {
            _instance.Log.LogWarning("[MobileKeyboardFix] PlayerPhysics type not found; WASD movement mapping unavailable.");
            return;
        }

        var method = physicsType.GetMethods(AccessTools.all).FirstOrDefault(m =>
        {
            if (m.Name != "SetNormalizedVelocity") return false;
            var p = m.GetParameters();
            return p.Length == 1 && p[0].ParameterType == typeof(Vector2);
        });

        if (method == null)
        {
            _instance.Log.LogWarning("[MobileKeyboardFix] PlayerPhysics.SetNormalizedVelocity(Vector2) not found.");
            return;
        }

        _instance._harmony.Patch(method, prefix: new HarmonyMethod(AccessTools.Method(typeof(MobileKeyboardFixPlugin), nameof(SetNormalizedVelocityPrefix))));
        _movementHookInstalled = true;
        _instance.Log.LogInfo("[MobileKeyboardFix] WASD/arrow movement hook installed on PlayerPhysics.SetNormalizedVelocity(Vector2).");
    }

    private static bool SetNormalizedVelocityPrefix(ref Vector2 __0)
    {
        _movementHookCalls++;
        if (_keyboardMove.sqrMagnitude > 0.001f)
        {
            __0 = _keyboardMove;
            if (_movementHookCalls == 1 || _movementHookCalls % 300 == 0)
                _instance?.Log.LogInfo("[MobileKeyboardFix] Movement input applied: " + __0);
        }
        return true;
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

            PollKeyboard(now);
            PollMouse(now);
        }
        catch (Exception ex)
        {
            _instance?.Log.LogWarning("[MobileKeyboardFix] Input poll error: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static void ScanDevices()
    {
        bool keyboard = AndroidInputDevices.HasPhysicalKeyboard();
        bool mouse = AndroidInputDevices.HasPhysicalMouse();

        if (keyboard != _hasPhysicalKeyboard)
        {
            _hasPhysicalKeyboard = keyboard;
            _instance?.Log.LogInfo(keyboard ? "[MobileKeyboardFix] Physical keyboard connected." : "[MobileKeyboardFix] Physical keyboard disconnected.");
            _lastInput = keyboard ? "Teclado conectado" : "Teclado desconectado";
        }

        if (mouse != _hasPhysicalMouse)
        {
            _hasPhysicalMouse = mouse;
            _instance?.Log.LogInfo(mouse ? "[MobileKeyboardFix] Physical mouse connected." : "[MobileKeyboardFix] Physical mouse disconnected.");
            _lastInput = mouse ? "Mouse conectado" : "Mouse desconectado";
        }
    }

    private static void PollKeyboard(float now)
    {
        Vector2 direction = Vector2.zero;
        AddKeyDirection(KeyCode.A, KeyCode.LeftArrow, Vector2.left, ref direction);
        AddKeyDirection(KeyCode.D, KeyCode.RightArrow, Vector2.right, ref direction);
        AddKeyDirection(KeyCode.W, KeyCode.UpArrow, Vector2.up, ref direction);
        AddKeyDirection(KeyCode.S, KeyCode.DownArrow, Vector2.down, ref direction);

        bool moving = direction.sqrMagnitude > 0.001f;
        _keyboardMove = moving ? Vector2.ClampMagnitude(direction, 1f) : Vector2.zero;

        if (moving || _keyboardWasMoving)
        {
            string current = string.Join("+", HeldKeys.Where(IsMovementKey).Select(k => k.ToString()));
            _heldKeys = string.IsNullOrEmpty(current) ? "nenhuma" : current;
            _lastInput = moving ? "Movendo: " + _heldKeys : "Movimento liberado";
        }
        _keyboardWasMoving = moving;

        foreach (KeyCode key in AllKeys)
        {
            bool down;
            try { down = Input.GetKey(key); }
            catch { continue; }

            if (down)
            {
                if (HeldKeys.Add(key))
                {
                    _lastInput = "Tecla pressionada: " + key;
                    if (IsActionKey(key))
                        _instance?.Log.LogInfo("[MobileKeyboardFix] Key down: " + key);
                }
            }
            else if (HeldKeys.Remove(key))
            {
                _lastInput = "Tecla solta: " + key;
                if (IsActionKey(key))
                    _instance?.Log.LogInfo("[MobileKeyboardFix] Key up: " + key);
            }
        }
    }

    private static void AddKeyDirection(KeyCode primary, KeyCode alternate, Vector2 vector, ref Vector2 direction)
    {
        if (Input.GetKey(primary) || Input.GetKey(alternate))
            direction += vector;
    }

    private static bool IsMovementKey(KeyCode key)
    {
        return key == KeyCode.W || key == KeyCode.A || key == KeyCode.S || key == KeyCode.D ||
               key == KeyCode.UpArrow || key == KeyCode.DownArrow ||
               key == KeyCode.LeftArrow || key == KeyCode.RightArrow;
    }

    private static bool IsActionKey(KeyCode key)
    {
        return key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.Escape ||
               key == KeyCode.Backspace || key == KeyCode.Tab || key == KeyCode.Space;
    }

    private static void PollMouse(float now)
    {
        if (Input.GetMouseButtonDown(0)) _lastInput = "Mouse: clique esquerdo";
        else if (Input.GetMouseButtonDown(1)) _lastInput = "Mouse: clique direito";
        else if (Input.GetMouseButtonDown(2)) _lastInput = "Mouse: clique do meio";

        Vector3 position = Input.mousePosition;
        if ((position - _lastMousePosition).sqrMagnitude > 4f)
        {
            _lastMousePosition = position;
            _lastMouseMoveAt = now;
            _lastInput = "Mouse movendo";
        }

        Vector2 scroll = Input.mouseScrollDelta;
        if (Mathf.Abs(scroll.y) > 0.01f)
            _lastInput = "Mouse scroll: " + scroll.y;
    }

    private static void HudOnGUIPostfix()
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        GUI.depth = 0;
        GUI.Box(new Rect(12f, 12f, 330f, 146f), "Mobile Keyboard Fix v0.3.0");
        GUI.Label(new Rect(22f, 38f, 310f, 20f), "Teclado: " + (_hasPhysicalKeyboard ? "CONECTADO" : "nao detectado"));
        GUI.Label(new Rect(22f, 58f, 310f, 20f), "Mouse: " + (_hasPhysicalMouse ? "CONECTADO" : "nao detectado"));
        GUI.Label(new Rect(22f, 78f, 310f, 20f), "Hook movimento: DESATIVADO (modo seguro)");
        GUI.Label(new Rect(22f, 98f, 310f, 20f), "Chamadas: " + _movementHookCalls);
        GUI.Label(new Rect(22f, 118f, 310f, 20f), "Teclas: " + _heldKeys + " | " + _lastInput);
    }

    public override bool Unload()
    {
        _harmony?.UnpatchSelf();
        HeldKeys.Clear();
        _keyboardMove = Vector2.zero;
        _keyboardWasMoving = false;
        _movementHookCalls = 0;
        _movementHookInstalled = false;
        _hasPhysicalKeyboard = false;
        _hasPhysicalMouse = false;
        _discoveryStarted = false;
        return true;
    }
}