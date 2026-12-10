using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace UrbanJump
{
    /// <summary>
    /// Reflection helpers for HDRP-specific components and settings (decal projectors, local
    /// volumetric fog, HD light data, volume overrides, material keyword reset).
    ///
    /// Why reflection: HDRP renames members between versions. Going through names means a
    /// renamed member logs one clear warning ("could not set X.Y") instead of a compile error
    /// that would block the whole project. If you see such a warning, set that value by hand
    /// in the inspector. Everything else still works.
    /// </summary>
    public static class HdrpBridge
    {
        public const string Ns = "UnityEngine.Rendering.HighDefinition.";

        static readonly Dictionary<string, Type> s_types = new Dictionary<string, Type>();
        static readonly HashSet<string> s_warned = new HashSet<string>();

        public static Type FindType(string fullName)
        {
            if (s_types.TryGetValue(fullName, out Type t)) return t;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                t = a.GetType(fullName, false);
                if (t != null) break;
            }
            s_types[fullName] = t;
            return t;
        }

        public static Component AddComponent(GameObject go, string typeName)
        {
            Type t = FindType(typeName.Contains(".") ? typeName : Ns + typeName);
            if (t == null)
            {
                WarnOnce("type:" + typeName, $"[UrbanJump] HDRP type '{typeName}' not found. Is HDRP installed?");
                return null;
            }
            Component c = go.GetComponent(t);
            return c != null ? c : go.AddComponent(t);
        }

        public static Component GetOrAdd(GameObject go, string typeName) => AddComponent(go, typeName);

        /// <summary>Sets a field or property by name, converting enums from strings and numbers between types.</summary>
        public static bool Set(object target, string member, object value)
        {
            if (target == null) return false;
            Type t = target.GetType();
            const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            PropertyInfo p = t.GetProperty(member, f);
            if (p != null && p.CanWrite)
            {
                if (TryConvert(value, p.PropertyType, out object v))
                {
                    try { p.SetValue(target, v); return true; }
                    catch (Exception e) { WarnOnce(t.Name + "." + member, $"[UrbanJump] Could not set {t.Name}.{member}: {e.InnerException?.Message ?? e.Message}"); return false; }
                }
            }
            FieldInfo fi = t.GetField(member, f);
            if (fi != null && TryConvert(value, fi.FieldType, out object fv))
            {
                fi.SetValue(target, fv);
                return true;
            }
            WarnOnce(t.Name + "." + member, $"[UrbanJump] Could not set {t.Name}.{member} (member missing or type mismatch). Set it by hand if needed.");
            return false;
        }

        public static object Get(object target, string member)
        {
            if (target == null) return null;
            Type t = target.GetType();
            const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            PropertyInfo p = t.GetProperty(member, f);
            if (p != null && p.CanRead) return p.GetValue(target);
            FieldInfo fi = t.GetField(member, f);
            return fi?.GetValue(target);
        }

        /// <summary>Sets a field inside a struct-valued member (e.g. LocalVolumetricFog.parameters.meanFreePath).</summary>
        public static bool SetInStruct(object target, string structMember, string field, object value)
        {
            object boxed = Get(target, structMember);
            if (boxed == null)
            {
                WarnOnce(structMember, $"[UrbanJump] Could not read {target?.GetType().Name}.{structMember}");
                return false;
            }
            if (!Set(boxed, field, value)) return false;
            return Set(target, structMember, boxed);
        }

        /// <summary>Calls a method by name with the given arguments (first overload with a matching parameter count).</summary>
        public static bool Invoke(object target, string method, params object[] args)
        {
            if (target == null) return false;
            foreach (MethodInfo m in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (m.Name != method || m.GetParameters().Length != args.Length) continue;
                var pars = m.GetParameters();
                var conv = new object[args.Length];
                bool ok = true;
                for (int i = 0; i < args.Length && ok; i++) ok = TryConvert(args[i], pars[i].ParameterType, out conv[i]);
                if (!ok) continue;
                try { m.Invoke(target, conv); return true; }
                catch (Exception e) { WarnOnce(method, $"[UrbanJump] {method} failed: {e.InnerException?.Message ?? e.Message}"); return false; }
            }
            WarnOnce(target.GetType().Name + "." + method, $"[UrbanJump] Method {target.GetType().Name}.{method} not found.");
            return false;
        }

        static bool TryConvert(object value, Type to, out object result)
        {
            result = value;
            if (value == null) return !to.IsValueType;
            Type from = value.GetType();
            if (to.IsAssignableFrom(from)) return true;
            try
            {
                if (to.IsEnum)
                {
                    if (value is string s) { result = Enum.Parse(to, s, true); return true; }
                    result = Enum.ToObject(to, Convert.ToInt32(value));
                    return true;
                }
                if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(to))
                {
                    result = Convert.ChangeType(value, to);
                    return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        public static void WarnOnce(string key, string message)
        {
            if (s_warned.Add(key)) Debug.LogWarning(message);
        }

        // ------------------------------------------------------------------ Lights

        /// <summary>
        /// Creates a Light with HDRP's additional data. Intensity is in lumens for point/spot
        /// lights and lux for directional lights.
        /// </summary>
        public static Light CreateLight(Transform parent, string name, LightType type, Vector3 position, Quaternion rotation,
            Color color, float intensity, float range, float spotAngle = 60f, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var light = go.AddComponent<Light>();
            light.type = type;
            AddComponent(go, "HDAdditionalLightData");
            Set(light, "lightUnit", type == LightType.Directional ? "Lux" : "Lumen");
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            if (type == LightType.Spot)
            {
                light.spotAngle = spotAngle;
                light.innerSpotAngle = spotAngle * 0.55f;
            }
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return light;
        }
    }
}
