using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

// AssetHandle, AssetReference and AssetLoadingOptions live in an assembly the plugin does not reference.
internal sealed class EraLogo : IDisposable
{
    internal Texture2D Main;
    internal Rect Content;
    internal readonly List<IDisposable> Handles = new List<IDisposable>();
    internal readonly List<UnityEngine.Object> Made = new List<UnityEngine.Object>();

    public void Dispose()
    {
        foreach (var handle in Handles) try { handle.Dispose(); } catch (Exception) { }
        foreach (var made in Made) if (made != null) UnityEngine.Object.Destroy(made);
        Handles.Clear();
        Made.Clear();
    }
}

internal static class NativeEraLogos
{
    private static ManualLogSource log;
    private static object loader;
    private static MethodInfo loadTexture, loadGameObject, available;
    private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

    internal static void Initialize(ManualLogSource logger) => log = logger;

    internal static EraLogo Load(int boosterId, bool companion = false)
    {
        string key = boosterId + (companion ? "-companion" : "");
        var logo = new EraLogo();
        try
        {
            string name = Name(boosterId, companion);
            logo.Main = LoadAssetTexture(name, logo.Handles, logo.Made);
            if (logo.Main != null)
            {
                logo.Content = ContentRect(logo.Main) ?? new Rect(0, 0, logo.Main.width, logo.Main.height);
                return logo;
            }
            Warn(key, "logo texture unavailable: " + name);
        }
        catch (Exception error) { Warn(key, (error.InnerException ?? error).Message); }
        logo.Dispose();
        return null;
    }

    private static string Name(int boosterId, bool companion)
    {
        string prefab = GameDbf.Booster?.GetRecord(boosterId)?.StorePrefab;
        if (string.IsNullOrEmpty(prefab) || !Available(prefab)) return null;
        var load = typeof(ShopUtils).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(method => method.Name == "LoadStorePackPrefab" && method.GetParameters().Length == 1);
        if (load == null) return null;
        object handle = load.Invoke(null, new[] { Enum.ToObject(load.GetParameters()[0].ParameterType, boosterId) });
        try
        {
            var def = (Asset(handle) as GameObject)?.GetComponent<StorePackDef>();
            if (def == null) return null;
            string main = def.GetLogoTextureName();
            if (!companion) return main;
            string child = def.GetMiniSetTextureName();
            return child == main || child == def.GetLogoTextureGlowName() ? null : child;
        }
        finally { (handle as IDisposable)?.Dispose(); }
    }

    // Localized first, then unlocalized (AssetLoadingOptions 0, then 1: PackLogo's own retry).
    internal static Texture2D LoadAssetTexture(string reference, ICollection<IDisposable> handles, ICollection<UnityEngine.Object> made)
    {
        if (string.IsNullOrEmpty(reference)) return null;
        foreach (int options in new[] { 0, 1 })
        {
            if (!Available(reference, options)) continue;
            object handle = LoadAsset(ref loadTexture, typeof(Texture), reference, options);
            if (handle is IDisposable disposable) handles.Add(disposable);
            var texture = Asset(handle) as Texture;
            if (texture == null) continue;
            if (texture is Texture2D plain) return plain;
            var copy = Copy(texture);
            made.Add(copy);
            return copy;
        }
        return null;
    }

    internal static GameObject LoadPrefabAsset(string reference, ICollection<IDisposable> handles)
    {
        foreach (int options in new[] { 0, 1 })
        {
            if (!Available(reference, options)) continue;
            object handle = LoadAsset(ref loadGameObject, typeof(GameObject), reference, options);
            if (handle is IDisposable disposable) handles.Add(disposable);
            if (Asset(handle) is GameObject prefab) return prefab;
        }
        return null;
    }

    private static object Loader() => loader ?? (loader = typeof(AssetLoader).GetMethod("Get", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null));

    internal static bool Available(string reference, int options = 0)
    {
        object assets = Loader();
        if (assets == null) return false;
        if (available == null)
            available = assets.GetType().GetMethods().FirstOrDefault(method => method.Name == "IsRuntimeAssetVariantAvailable" && method.GetParameters().Length == 2);
        if (available == null) return true;
        var parameters = available.GetParameters();
        return (bool)available.Invoke(assets, new[] { Reference(parameters[0].ParameterType, reference), Enum.ToObject(parameters[1].ParameterType, options) });
    }

    private static object LoadAsset(ref MethodInfo load, Type type, string reference, int options)
    {
        object assets = Loader() ?? throw new InvalidOperationException("asset loader unavailable");
        if (load == null)
            load = typeof(AssetLoader).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.Name == "LoadAsset" && method.IsGenericMethodDefinition)
                .First(method => method.GetParameters().Length == 2 && method.GetParameters()[0].ParameterType.Name == "AssetReference"
                    && method.GetParameters()[1].ParameterType.IsEnum)
                .MakeGenericMethod(type);
        var parameters = load.GetParameters();
        return load.Invoke(assets, new[] { Reference(parameters[0].ParameterType, reference), Enum.ToObject(parameters[1].ParameterType, options) });
    }

    private static object Reference(Type type, string value) => Activator.CreateInstance(type, value);

    // AssetHandle<T>.Asset (not op_Implicit: the handle has two).
    private static object Asset(object handle) =>
        handle?.GetType().GetProperty("Asset", BindingFlags.Public | BindingFlags.Instance)?.GetValue(handle, null);

    // GPU textures are not CPU-readable.
    private static Texture2D Copy(Texture source)
    {
        RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target, Vector2.one, Vector2.zero);
            RenderTexture.active = target;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false) { name = source.name + " (SoloStone copy)" };
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply(false, true);
            return copy;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static Rect? ContentRect(Texture source)
    {
        float shrink = Math.Min(1f, 256f / Math.Max(source.width, source.height));
        int width = Math.Max(1, (int)(source.width * shrink)), height = Math.Max(1, (int)(source.height * shrink));
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Texture2D copy = null;
        try
        {
            Graphics.Blit(source, target, Vector2.one, Vector2.zero);
            RenderTexture.active = target;
            copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            Color32[] pixels = copy.GetPixels32();
            int left = width, right = -1, bottom = height, top = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (pixels[y * width + x].a > 20)
                    {
                        if (x < left) left = x; if (x > right) right = x;
                        if (y < bottom) bottom = y; if (y > top) top = y;
                    }
            if (right < left || top < bottom) return null;
            float scale = 1f / shrink;
            float x0 = Math.Max(0, (left - 1) * scale), y0 = Math.Max(0, (bottom - 1) * scale);
            float x1 = Math.Min(source.width, (right + 2) * scale), y1 = Math.Min(source.height, (top + 2) * scale);
            if (x1 - x0 < 4 || y1 - y0 < 4) return null;
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }
        catch (Exception error) { Warn("bounds:" + source.name, error.Message); return null; }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }

    private static void Warn(string key, string message)
    {
        if (Warned.Add(key)) log?.LogInfo("ERA_PICKER logo " + key + " falls back to text: " + message);
    }
}
