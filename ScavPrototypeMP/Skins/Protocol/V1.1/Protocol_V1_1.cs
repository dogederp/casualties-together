using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
#if !SKIN_JSON_TESTS
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
#endif

// V1.1: the left sprites, the zip protocol marker and the side lookup.
// A left sprite is stored as drawn. The renderer flips it to cancel the body mirror.

// V1.1: the optional "left" section, shaped like "skins". a sprite without one uses its right sprite.
internal sealed partial class SkinJsonSet {
    internal readonly Dictionary<string, SkinGrid> Left = new Dictionary<string, SkinGrid>(StringComparer.Ordinal);
}

internal static partial class SkinJson {
    // V1, and the left section when the file says skinProtocol 1.1 or later.
    internal static bool TryParse(string json, int species, out SkinJsonSet set, out string error) {
        if (!TryParseV1(json, species, out set, out JObject root, out error)) {
            return false;
        }

        if (!MpSkinProtocol.TryReadVersion(root, out string version, out bool supportsLeft)) {
            set = null;
            error = "Skin file has protocol '" + root[MpSkinProtocol.VersionField] + "' this build cannot read.";
            return false;
        }

        if (supportsLeft) {
            ReadSection(root["left"] as JObject, SpeciesId(species), species, set.Left, set);
        }

        return true;
    }
}

#if !SKIN_JSON_TESTS
// V1.1: the sprites and zip PNGs of a skin.json, built once per file version.
internal static partial class SkinJsonFile {
    private sealed class BuiltSkin {
        internal string Key;
        internal Dictionary<string, Sprite> Rights;
        internal Dictionary<string, Sprite> Lefts;
        internal HashSet<string> ColoredWound;
        internal readonly List<Texture2D> Textures = new List<Texture2D>();
    }

    // how often the sprites and the PNGs were built, read by the live checks.
    internal static int SpriteBuildCount;
    internal static int PngBuildCount;

    private static BuiltSkin _built;
    private static string _entriesKey;
    private static List<KeyValuePair<string, byte[]>> _entries;

    // the cached sprites of a slot's skin.json, left twins mirrored. callers copy from them.
    internal static bool TryLoad(string slotRoot, int species, out Dictionary<string, Sprite> rights,
        out Dictionary<string, Sprite> lefts, out HashSet<string> coloredWound, out string error) {
        error = null;
        string key = VersionKey(SlotPath(slotRoot), species);
        if (key != null && _built != null && _built.Key == key) {
            rights = _built.Rights;
            lefts = _built.Lefts;
            coloredWound = _built.ColoredWound;
            return true;
        }

        rights = null;
        lefts = null;
        coloredWound = null;
        if (!TryReadText(SlotPath(slotRoot), out string text, out error)
            || !SkinJson.TryParse(text, species, out SkinJsonSet set, out error)) {
            return false;
        }

        SpriteBuildCount++;
        BuiltSkin built = new BuiltSkin { Key = key };
        built.Rights = RightSprites(set, built.Textures, out built.ColoredWound);
        built.Lefts = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, SkinGrid> pair in set.Left) {
            // no wound view twins, a twin needs its right sprite.
            if (IsWoundName(pair.Key) || !built.Rights.ContainsKey(pair.Key)) {
                continue;
            }

            // stored as drawn. the shoe and the head flip it to cancel the body mirror.
            built.Lefts[pair.Key] = ToSprite(pair.Key, pair.Value, built.Textures);
        }

        WarnBadColors(slotRoot, set);
        DisposeBuilt();
        _built = built;
        rights = built.Rights;
        lefts = built.Lefts;
        coloredWound = built.ColoredWound;
        return true;
    }

    // the sprites of the replaced skin are dropped. the caller applies the new ones right after.
    private static void DisposeBuilt() {
        if (_built == null) {
            return;
        }

        foreach (Sprite sprite in _built.Rights.Values) {
            UnityEngine.Object.Destroy(sprite);
        }

        foreach (Sprite sprite in _built.Lefts.Values) {
            UnityEngine.Object.Destroy(sprite);
        }

        foreach (Texture2D texture in _built.Textures) {
            UnityEngine.Object.Destroy(texture);
        }

        _built = null;
    }

    // the PNG entries of a skin.json for the zip sent to other players.
    internal static List<KeyValuePair<string, byte[]>> ToPngEntries(string slotRoot, int species) {
        string key = VersionKey(SlotPath(slotRoot), species);
        if (key != null && _entriesKey == key) {
            return _entries;
        }

        PngBuildCount++;
        List<KeyValuePair<string, byte[]>> entries = new List<KeyValuePair<string, byte[]>>();
        if (!TryReadText(SlotPath(slotRoot), out string text, out string error)
            || !SkinJson.TryParse(text, species, out SkinJsonSet set, out error)) {
            SpriteReplacerPlugin.Log.LogWarning("skin.json in " + slotRoot + " was not shared: " + error);
            return entries;
        }

        List<string> rightNames = new List<string>(set.Right.Keys);
        rightNames.Sort(StringComparer.Ordinal);
        foreach (string name in rightNames) {
            entries.Add(RightPngEntry(name, set.Right[name]));
            if (!IsWoundName(name) && set.Left.TryGetValue(name, out SkinGrid left)) {
                // as drawn, the receiver mirrors it.
                entries.Add(new KeyValuePair<string, byte[]>("Body/" + name + SideSprites.LeftSuffix + ".png", Encode(left)));
            }
        }

        _entriesKey = key;
        _entries = entries;
        return entries;
    }
}

// V1.1: the protocol marker and the side sprites of a skin zip.
internal sealed partial class MpSkinPackage {
    // "1.0" when the zip has no marker entry.
    internal string Protocol = MpSkinProtocol.Legacy;
    internal bool SupportsLeft;

    // old clients skip protocol.json and still read the right-facing sprites.
    private static void WriteProtocolMarker(ZipArchive zip) {
        byte[] markerBytes = Encoding.UTF8.GetBytes(MpSkinProtocol.MarkerJson);
        using (Stream markerStream = zip.CreateEntry(MpSkinProtocol.MarkerEntry).Open()) {
            markerStream.Write(markerBytes, 0, markerBytes.Length);
        }
    }

    // false: a version this build cannot read. no protocol.json is the original protocol.
    private bool ReadProtocolMarker(ZipArchive zip) {
        ZipArchiveEntry marker = zip.GetEntry(MpSkinProtocol.MarkerEntry);
        if (marker == null) {
            return true;
        }

        if (marker.Length > MpSkinProtocol.MaxMarkerLength) {
            return false;
        }

        JObject root;
        try {
            using (StreamReader reader = new StreamReader(marker.Open(), Encoding.UTF8)) {
                root = JObject.Parse(reader.ReadToEnd());
            }
        } catch (Exception) {
            return false;
        }

        if (!MpSkinProtocol.TryReadVersion(root, out string version, out bool supportsLeft)) {
            SpriteReplacerPlugin.Log.LogWarning("Skin package has protocol '" + root[MpSkinProtocol.VersionField] + "' this build cannot read.");
            return false;
        }

        Protocol = version;
        SupportsLeft = supportsLeft;
        return true;
    }

    // the wound view has no side sprites, and a 1.0 zip has none at all.
    private bool AcceptsSideEntry(string folder) {
        return SupportsLeft && folder != "WoundView";
    }
}

internal static class BodySwitchDirPatch {
    private static void Postfix(Body __instance) {
        SpriteReplacerPlugin.OnBodyDirectionChanged(__instance);
    }
}
#endif
