using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace GunsNGoblinsChineseFontFix
{
    [BepInPlugin("local.gunsngoblins.chinesefontfix", "Guns n Goblins Chinese Font Fix", "1.6.0")]
    [BepInDependency("gravydevsupreme.xunity.autotranslator", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class ChineseFontFixPlugin : BaseUnityPlugin
    {
        private static readonly string[] FontFiles =
        {
            "Deng.ttf", "simhei.ttf", "msyh.ttc", "NotoSansSC-VF.ttf"
        };

        private TMP_FontAsset chineseFont;
        private bool initialLogged;
        private string lastCharacters = string.Empty;
        private string lastMissing = string.Empty;
        private readonly HashSet<char> provisionedCharacters = new HashSet<char>();

        private void Start()
        {
            StartCoroutine(MaintainFonts());
        }

        private IEnumerator MaintainFonts()
        {
            yield return null;
            while (true)
            {
                if (chineseFont == null)
                {
                    chineseFont = CreateChineseFont();
                }

                if (chineseFont != null)
                {
                    int fallbacks = PatchFallbacks();
                    int glyphs = AddRequiredGlyphs();
                    int texts = ForceChineseText();
                    if (!initialLogged)
                    {
                        Logger.LogInfo("Chinese font ready: " + chineseFont.name);
                        Logger.LogInfo("Initial fallback tables patched: " + fallbacks);
                        Logger.LogInfo("Initial Chinese glyphs added: " + glyphs);
                        Logger.LogInfo("Initial Chinese text components forced: " + texts);
                        initialLogged = true;
                    }
                    else if (fallbacks > 0 || glyphs > 0 || texts > 0)
                    {
                        Logger.LogInfo("Late-loaded UI patched. Fonts: " + fallbacks +
                            ", glyphs: " + glyphs + ", Chinese texts: " + texts);
                    }
                }
                yield return new WaitForSeconds(0.75f);
            }
        }

        private TMP_FontAsset CreateChineseFont()
        {
            Type[] signature =
            {
                typeof(string), typeof(int), typeof(int), typeof(int),
                typeof(GlyphRenderMode), typeof(int), typeof(int),
                typeof(AtlasPopulationMode), typeof(bool)
            };
            MethodInfo createFromFile = typeof(TMP_FontAsset).GetMethod(
                "CreateFontAsset",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                signature,
                null);

            if (createFromFile == null)
            {
                Logger.LogError("Unity TMP file-font factory was not found.");
                return null;
            }

            string fontsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            for (int i = 0; i < FontFiles.Length; i++)
            {
                string path = Path.Combine(fontsDirectory, FontFiles[i]);
                if (!File.Exists(path))
                {
                    continue;
                }

                try
                {
                    object[] arguments =
                    {
                        path, 0, 48, 8, GlyphRenderMode.SDFAA,
                        4096, 4096, AtlasPopulationMode.Dynamic, true
                    };
                    TMP_FontAsset asset = createFromFile.Invoke(null, arguments) as TMP_FontAsset;
                    if (asset == null)
                    {
                        Logger.LogWarning("TMP rejected Chinese font file: " + path);
                        continue;
                    }

                    asset.name = "GunsNGoblins Dynamic Chinese (" + FontFiles[i] + ")";
                    asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                    asset.isMultiAtlasTexturesEnabled = true;
                    DontDestroyOnLoad(asset);
                    Logger.LogInfo("Created dynamic Chinese TMP font directly from file: " + path);
                    PreloadTranslationGlyphs(asset);
                    return asset;
                }
                catch (Exception ex)
                {
                    Exception cause = ex is TargetInvocationException && ex.InnerException != null
                        ? ex.InnerException : ex;
                    Logger.LogWarning("Could not create TMP font from " + path + ": " + cause);
                }
            }
            return null;
        }

        private void PreloadTranslationGlyphs(TMP_FontAsset asset)
        {
            string root = Path.Combine(Paths.BepInExRootPath, "Translation", "zh-CN", "Text");
            SortedSet<char> characters = new SortedSet<char>();
            if (Directory.Exists(root))
            {
                string[] files = Directory.GetFiles(root, "*.txt", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string content = File.ReadAllText(files[i], Encoding.UTF8);
                    for (int c = 0; c < content.Length; c++)
                        if (!char.IsControl(content[c])) characters.Add(content[c]);
                }
            }

            StringBuilder builder = new StringBuilder(characters.Count);
            foreach (char c in characters) builder.Append(c);
            string requested = builder.ToString();
            string missing;
            bool success = asset.TryAddCharacters(requested, out missing, true);
            missing = missing ?? string.Empty;
            for (int i = 0; i < requested.Length; i++)
                if (missing.IndexOf(requested[i]) < 0) provisionedCharacters.Add(requested[i]);
            Logger.LogInfo("Preloaded translation glyphs: " + provisionedCharacters.Count +
                ", missing: " + missing.Length + ", success: " + success);
            if (missing.Length > 0) Logger.LogWarning("Preload still lacks characters: " + missing);
        }
        private int AddRequiredGlyphs()
        {
            TMP_Text[] texts = Resources.FindObjectsOfTypeAll<TMP_Text>();
            SortedSet<char> set = new SortedSet<char>();
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (text == null || !ContainsChinese(text.text)) continue;
                for (int c = 0; c < text.text.Length; c++)
                    if (!char.IsControl(text.text[c]) && !provisionedCharacters.Contains(text.text[c])) set.Add(text.text[c]);
            }

            StringBuilder builder = new StringBuilder(set.Count);
            foreach (char c in set) builder.Append(c);
            string characters = builder.ToString();
            if (characters.Length == 0 || characters == lastCharacters) return 0;
            lastCharacters = characters;

            string missing;
            bool success = chineseFont.TryAddCharacters(characters, out missing, true);
            missing = missing ?? string.Empty;
            for (int i = 0; i < characters.Length; i++)
                if (missing.IndexOf(characters[i]) < 0) provisionedCharacters.Add(characters[i]);
            if (!success && missing != lastMissing)
            {
                Logger.LogWarning("Chinese font still lacks characters: " + missing);
                lastMissing = missing;
            }
            return characters.Length - missing.Length;
        }

        private int PatchFallbacks()
        {
            int patched = 0;
            TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            for (int i = 0; i < fonts.Length; i++)
            {
                TMP_FontAsset font = fonts[i];
                if (font == null || font == chineseFont) continue;
                List<TMP_FontAsset> list = font.fallbackFontAssetTable;
                if (list == null)
                {
                    list = new List<TMP_FontAsset>();
                    font.fallbackFontAssetTable = list;
                }
                if (!list.Contains(chineseFont))
                {
                    list.Insert(0, chineseFont);
                    patched++;
                }
            }

            List<TMP_FontAsset> global = TMP_Settings.fallbackFontAssets;
            if (global == null)
            {
                global = new List<TMP_FontAsset>();
                TMP_Settings.fallbackFontAssets = global;
            }
            if (!global.Contains(chineseFont))
            {
                global.Insert(0, chineseFont);
                patched++;
            }
            return patched;
        }

        private int ForceChineseText()
        {
            int forced = 0;
            TMP_Text[] texts = Resources.FindObjectsOfTypeAll<TMP_Text>();
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text text = texts[i];
                if (text == null || !ContainsChinese(text.text)) continue;
                if (text.font != chineseFont)
                {
                    text.font = chineseFont;
                    forced++;
                }
                text.havePropertiesChanged = true;
                text.ForceMeshUpdate(true, true);
            }
            return forced;
        }

        private static bool ContainsChinese(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if ((c >= '\u3400' && c <= '\u4DBF') ||
                    (c >= '\u4E00' && c <= '\u9FFF') ||
                    (c >= '\uF900' && c <= '\uFAFF')) return true;
            }
            return false;
        }
    }
}




