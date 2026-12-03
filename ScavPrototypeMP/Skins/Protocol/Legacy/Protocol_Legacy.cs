using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEngine;

// Legacy: reading the PNG folders of a slot and zipping them for other players.

// Legacy: one PNG per sprite in a slot's Body, Head and WoundView folders, named like the sprite.
internal static class LegacySkinFolder {
    // a Body or Head file with a side or copy suffix goes under its full key. the wound view has none.
    internal static void Load(string folder, bool isWoundView, IDictionary<string, Sprite> into,
        ISet<string> coloredWound) {
        if (!Directory.Exists(folder)) {
            return;
        }

        foreach (string file in Directory.GetFiles(folder, "*.png")) {
            string fileName = Path.GetFileNameWithoutExtension(file);
            string key = fileName;
            string spriteName = fileName;

            if (SideSprites.TryParse(fileName, out string baseName, out bool hasFacing,
                out bool isRight, out LimbSide limbSide)) {
                if (isWoundView) {
                    continue;
                }

                spriteName = baseName;
                key = SideSprites.Key(baseName, hasFacing, isRight, limbSide);
            }

            byte[] data = File.ReadAllBytes(file);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            if (!ImageConversion.LoadImage(tex, data)) {
                UnityEngine.Object.Destroy(tex);
                SpriteReplacerPlugin.Log.LogWarning("Could not decode sprite: " + file);
                continue;
            }

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 8f);
            sprite.name = spriteName;
            into[key] = sprite;

            if (isWoundView && HasColorPixels(tex)) {
                coloredWound.Add(spriteName);
            }
        }
    }

    private static bool HasColorPixels(Texture2D tex) {
        Color32[] pixels = tex.GetPixels32();
        for (int i = 0; i < pixels.Length; i++) {
            Color32 p = pixels[i];
            if (p.a < 128) {
                continue;
            }

            if (p.r != p.g || p.g != p.b) {
                return true;
            }
        }

        return false;
    }
}

// Legacy: a skin zip made from the PNG folders of a slot.
internal sealed partial class MpSkinPackage {
    private static void AddFolder(ZipArchive zip, string folder, string entryFolder, SHA256 content) {
        if (!Directory.Exists(folder)) {
            return;
        }

        string[] files = Directory.GetFiles(folder, "*.png");
        Array.Sort(files, StringComparer.Ordinal);

        int dropped = 0;
        System.Text.StringBuilder droppedNames = new System.Text.StringBuilder();
        foreach (string file in files) {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!SkinImporter.IsPackableSpriteName(name)) {
                dropped++;
                if (dropped <= 8) {
                    if (droppedNames.Length > 0) {
                        droppedNames.Append(',');
                    }
                    droppedNames.Append(name);
                }
                continue;
            }

            byte[] data = File.ReadAllBytes(file);
            string entryName = entryFolder + "/" + Path.GetFileName(file);
            HashPart(content, entryName, data);

            ZipArchiveEntry entry = zip.CreateEntry(entryName);
            using Stream target = entry.Open();
            target.Write(data, 0, data.Length);
        }

        if (dropped > 0) {
            SkinTrace.Problem("zip-dropped", "folder=" + entryFolder
                + " dropped=" + dropped
                + " names=" + droppedNames);
        }
    }

    private static bool HasColorPixels(Texture2D tex) {
        Color32[] pixels = tex.GetPixels32();
        for (int i = 0; i < pixels.Length; i++) {
            Color32 p = pixels[i];
            if (p.a < 128) {
                continue;
            }

            if (p.r != p.g || p.g != p.b) {
                return true;
            }
        }

        return false;
    }
}
