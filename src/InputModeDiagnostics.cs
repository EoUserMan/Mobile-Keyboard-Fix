using System;
using System.Reflection;
using BepInEx.Logging;

internal static class InputModeDiagnostics
{
    private static bool _completed;

    public static void Scan(ManualLogSource log)
    {
        if (_completed) return;
        _completed = true;

        int hits = 0;
        log.LogInfo("[MobileKeyboardFix] Starting Among Us input-mode discovery.");

        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            string assemblyName;
            try { assemblyName = assembly.GetName().Name ?? ""; }
            catch { continue; }

            if (!assemblyName.Contains("Assembly-CSharp", StringComparison.OrdinalIgnoreCase))
                continue;

            Type[] types;
            try { types = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types; }
            catch (Exception ex)
            {
                log.LogWarning("[MobileKeyboardFix] Could not inspect " + assemblyName + ": " + ex.GetType().Name);
                continue;
            }

            foreach (Type type in types)
            {
                if (type == null) continue;
                string typeName = type.FullName ?? type.Name;
                bool interestingType =
                    Contains(typeName, "input") || Contains(typeName, "keyboard") ||
                    Contains(typeName, "mouse") || Contains(typeName, "touch") ||
                    Contains(typeName, "joystick") || Contains(typeName, "controller") ||
                    Contains(typeName, "platform");

                try
                {
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                               BindingFlags.Instance | BindingFlags.Static |
                                               BindingFlags.DeclaredOnly;

                    foreach (MethodInfo method in type.GetMethods(flags))
                    {
                        string methodName = method.Name ?? "";
                        if (!interestingType && !IsInteresting(methodName)) continue;
                        if (!IsInteresting(methodName) && !interestingType) continue;
                        if (hits >= 160) break;

                        string parameters = string.Join(", ", Array.ConvertAll(
                            method.GetParameters(), p => p.ParameterType.Name));
                        log.LogInfo("[MobileKeyboardFix][DISCOVERY] " + typeName + "." +
                                    methodName + "(" + parameters + ")");
                        hits++;
                    }

                    foreach (FieldInfo field in type.GetFields(flags))
                    {
                        if (!interestingType && !IsInteresting(field.Name)) continue;
                        if (hits >= 160) break;
                        log.LogInfo("[MobileKeyboardFix][DISCOVERY] " + typeName + "." +
                                    field.Name + " : " + field.FieldType.Name);
                        hits++;
                    }

                    foreach (PropertyInfo property in type.GetProperties(flags))
                    {
                        if (!interestingType && !IsInteresting(property.Name)) continue;
                        if (hits >= 160) break;
                        log.LogInfo("[MobileKeyboardFix][DISCOVERY] " + typeName + "." +
                                    property.Name + " : " + property.PropertyType.Name);
                        hits++;
                    }
                }
                catch
                {
                    // Some IL2CPP-generated reflection members are not fully inspectable.
                }

                if (hits >= 160) break;
            }

            log.LogInfo("[MobileKeyboardFix] Discovery scan finished; candidates logged: " + hits);
        }

        if (hits == 0)
            log.LogWarning("[MobileKeyboardFix] No input-mode members found in Assembly-CSharp. Check generated interop assemblies.");
    }

    private static bool IsInteresting(string value)
    {
        return Contains(value, "input") || Contains(value, "keyboard") ||
               Contains(value, "mouse") || Contains(value, "touch") ||
               Contains(value, "joystick") || Contains(value, "controller") ||
               Contains(value, "platform") || Contains(value, "mobile") ||
               Contains(value, "pcmode") || Contains(value, "mode");
    }

    private static bool Contains(string value, string part)
    {
        return value.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}