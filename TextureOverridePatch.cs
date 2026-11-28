using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using ProjectTower;

namespace SaS1Resalter
{
    /// <summary>
    /// Replaces any texture asset with a PNG override from
    /// BepInEx/config/amione.SaS1Resalter/textures/&lt;name&gt;.png when one exists.
    ///
    /// The hook is FNA's Texture2DReader.Read, not ContentManager.Load&lt;T&gt;. ContentManager.Load
    /// is a shared generic method, so patching a closed Texture2D instantiation also intercepts
    /// Effect loads and breaks the raw .fxb path for Content/fx/main. Texture2DReader only runs
    /// for texture content, so effects and every other asset type keep their vanilla loader.
    /// Everything is fail-safe: a missing override, a bad PNG or an unavailable graphics device
    /// lets the vanilla XNB read run.
    /// </summary>
    [HarmonyPatch]
    public static class TextureOverridePatch
    {
        private static string TexturesDir
        {
            get { return Path.Combine(Plugin.OverrideRoot, "textures"); }
        }

        private static MethodBase TargetMethod()
        {
            var readerType = AccessTools.TypeByName(
                "Microsoft.Xna.Framework.Content.Texture2DReader"
            );
            return readerType == null
                ? null
                : AccessTools.Method(
                    readerType,
                    "Read",
                    new[] { typeof(ContentReader), typeof(Texture2D) }
                );
        }

        private static bool Prefix(ContentReader reader, ref Texture2D __result)
        {
            var assetName = reader == null ? null : reader.AssetName;

            try
            {
                var pngPath = ResolveOverridePath(assetName);
                if (pngPath == null) return true;

                var texture = LoadTextureFromPng(pngPath);
                if (texture == null) return true;

                __result = texture;
                Plugin.Instance.Log.LogInfo("[TextureOverride] " + assetName + " -> " + pngPath);
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Instance.Log.LogWarning(
                    "[TextureOverride] Override failed for '" + assetName + "', using vanilla: " + ex.Message
                );
                return true;
            }
        }

        private static string ResolveOverridePath(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return null;
            var name = assetName.Replace('\\', '/');
            var slash = name.LastIndexOf('/');
            if (slash >= 0) name = name.Substring(slash + 1);
            if (name.EndsWith(".xnb", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            if (name.Length == 0) return null;

            var path = Path.Combine(TexturesDir, name + ".png");
            return File.Exists(path) ? path : null;
        }

        private static Texture2D LoadTextureFromPng(string pngPath)
        {
            var device = SpriteTools.sprite == null ? null : SpriteTools.sprite.GraphicsDevice;
            if (device == null)
            {
                Plugin.Instance.Log.LogWarning("[TextureOverride] No GraphicsDevice yet, using vanilla.");
                return null;
            }

            var image = PngDecoder.Decode(File.ReadAllBytes(pngPath));
            var texture = new Texture2D(device, image.Width, image.Height);
            var pixels = new Color[image.Width * image.Height];
            for (var i = 0; i < pixels.Length; i++)
            {
                var offset = i * 4;
                pixels[i] = Color.FromNonPremultiplied(
                    image.Rgba[offset],
                    image.Rgba[offset + 1],
                    image.Rgba[offset + 2],
                    image.Rgba[offset + 3]
                );
            }
            texture.SetData(pixels);
            return texture;
        }
    }
}
