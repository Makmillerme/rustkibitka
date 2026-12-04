// MiniMap Round by MixMods (mixapps.store). Licence: plugins/hud/LICENCE.txt, free to run and change on your own servers.
// Modified for rustkibitka: the map image is the vanilla Rust map render (MapImageRenderer), heading arrow, monument names,
// five zoom steps, a names toggle instead of the MixCore HUB button, buttons and ring scale with the map size.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Facepunch;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins;

/// <summary>Draws a round minimap with zoom buttons in the top right of every player's screen.</summary>⁠​‌‌​‌‌​‌​‌‌​‌​​‌​‌‌‌‌​​​​‌‌​‌‌​‌​‌‌​‌‌‌‌​‌‌​​‌​​​‌‌‌​​‌‌​​‌​‌‌‌‌​‌‌​‌‌​‌​‌‌​‌​​‌​‌‌​‌‌‌​​‌‌​‌​​‌​‌‌​‌‌​‌​‌‌​​​​‌​‌‌‌​​​​​​‌​‌‌​‌​‌‌‌​​‌​​‌‌​‌‌‌‌​‌‌‌​‌​‌​‌‌​‌‌‌​​‌‌​​‌​​​​‌​‌‌‌‌​​‌‌​​​‌​​‌​‌‌‌​​​‌‌​​​​​​‌​‌‌‌​​​‌‌‌​​​⁠
[Info("MiniMapRound", "MiX apps / rustkibitka", "1.7.0")]
[Description("A round map in the top right, with round buttons under it. Uses the vanilla map render.")]
public class MiniMapRound : RustPlugin
{
    #region Fields

    private const string Root = "RoundRoot";
    private const string Map = "RoundMap";
    private const string Dot = "RoundDot";
    private const string GridName = "RoundGrid";
    private const string Window = "RoundWindow";
    private const string RingName = "RoundRing";
    private const string BtnIn = "RoundIn";
    private const string BtnOut = "RoundOut";
    private const string BtnNames = "RoundNames";
    private const string BtnClose = "RoundClose";
    private const string OpenName = "RoundOpen";
    private const string HiddenFile = "MiniMapRound_hidden";
    private const string DimName = "RoundDim";
    private const string SpotsLayer = "RoundSpots";
    private const string MarksLayer = "RoundMarks";
    private const string MarkPrefix = "RMk_";
    private const int Res = 512;

    // ring.png geometry in texture pixels (701 x 808). The hole is where the map shows, the slots are the four round wells at the bottom,
    // the close well sits on the rim at the top right.
    private const float HoleD = 548f;
    private const float HoleX = 345f;
    private const float HoleY = 347.4f;
    private const float SlotX0 = 222.4f;
    private const float SlotStep = 84f;
    private const float SlotY = 714.6f;
    private const float SlotHit = 68f;
    private const float CloseX = 576.1f;
    private const float CloseY = 102.6f;
    private const float CloseHit = 46f;
    private const float RingW = 701f;
    private const float RingH = 808f;
    // The map window is slightly larger than the hole, so no gap shows under the inner edge of the ring.
    private const float Overlap = 4f;
    private const string BoldFont = "robotocondensed-bold.ttf";
    private const int LastZoom = 4;
    private const int NamesFromStep = 2;
    private const int Ocean = 128;
    private const int River = 16384;
    private const int Lake = 65536;
    private const int Offshore = 262144;

    // Step 0 is the whole map fitted into the circle, the rest are map widths in window widths.
    private static readonly float[] ZoomFactors = { 0f, 2f, 4f, 8f, 16f };

    private const string DefaultSea = "0.125 0.408 0.580 1";

    private ConfigData _config;
    private readonly HashSet<ulong> _hidden = new HashSet<ulong>();
    private readonly HashSet<ulong> _noNames = new HashSet<ulong>();
    private readonly HashSet<ulong> _noMarks = new HashSet<ulong>();
    private readonly HashSet<ulong> _spotsOn = new HashSet<ulong>();
    private readonly Dictionary<ulong, Dictionary<string, string>> _marks = new Dictionary<ulong, Dictionary<string, string>>();
    private readonly Dictionary<ulong, int> _zoom = new Dictionary<ulong, int>();
    private readonly Dictionary<ulong, string> _view = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> _pin = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> _grid = new Dictionary<ulong, string>();
    private readonly HashSet<ulong> _shown = new HashSet<ulong>();
    private readonly Dictionary<string, string> _art = new Dictionary<string, string>();
    private readonly List<Spot> _spots = new List<Spot>();
    private readonly string[] _arrows = new string[16];
    private Timer _timer;
    private Timer _markTimer;
    private string _png = "";
    private string _sea = DefaultSea;
    private bool _ready;
    private bool _arrowsReady;

    private class Spot
    {
        public string Token;
        public string English;
        public float X;
        public float Y;
    }

    /// <summary>lang → token → text from assets/localization (Facepunch game strings).</summary>
    private readonly Dictionary<string, Dictionary<string, string>> _phrases =
        new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ulong, string> _spotLang = new Dictionary<ulong, string>();
    private bool _phrasesTried;
    #endregion

    #region Config

    private class ConfigData
    {
        [JsonProperty("Map size")] public int Size = 170;
        [JsonProperty("Margin")] public int Margin = 16;
        [JsonProperty("Left shift")] public int Shift = 0;
        [JsonProperty("Refresh seconds")] public float Refresh = 0.1f;
        [JsonProperty("Use the vanilla map render")] public bool Vanilla = true;
        [JsonProperty("Map texture resolution")] public int Resolution = 2048;
        [JsonProperty("Max map image size KB")] public int MaxKb = 1200;
        [JsonProperty("Default zoom step (0 whole map, 4 closest)")] public int DefaultZoom = 2;
        [JsonProperty("Show heading arrow")] public bool HeadingArrow = true;
        [JsonProperty("Player marker size")] public int MarkerSize = 13;
        [JsonProperty("Show monument names")] public bool ShowNames = true;
        [JsonProperty("Show map notes (pins and death marker)")] public bool ShowNotes = true;
        [JsonProperty("Show team members")] public bool ShowTeam = true;
        [JsonProperty("Show world events (cargo ship, helicopters, crates, vendor)")] public bool ShowEvents = true;
        [JsonProperty("Marks refresh seconds")] public float MarkRefresh = 0.5f;
        [JsonProperty("Open button size")] public int OpenSize = 30;
        [JsonProperty("UI layer in the normal view (Under sits below every Rust screen and menu)")] public string Layer = "Under";
        [JsonProperty("Second copy for the inventory screen, layer name (empty turns it off)")] public string InventoryLayer = "Inventory";
        [JsonProperty("Map note icon height")] public int NoteIcon = 16;
        [JsonProperty("Death marker icon height")] public int DeathIcon = 22;
    }

    protected override void LoadDefaultConfig() => _config = new ConfigData();

    protected override void SaveConfig() => Config.WriteObject(_config, true);

    protected override void LoadConfig()
    {
        base.LoadConfig();
        try { _config = Config.ReadObject<ConfigData>() ?? new ConfigData(); }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            _config = new ConfigData();
        }
        if (_config.Size < 120) _config.Size = 120;
        if (_config.Size > 320) _config.Size = 320;
        if (_config.Margin < 0) _config.Margin = 0;
        if (_config.Shift < 0) _config.Shift = 0;
        if (_config.Refresh < 0.016f) _config.Refresh = 0.016f;
        if (_config.MarkRefresh < 0.1f) _config.MarkRefresh = 0.1f;
        if (_config.OpenSize < 28) _config.OpenSize = 28;
        if (_config.OpenSize > 96) _config.OpenSize = 96;
        if (string.IsNullOrWhiteSpace(_config.Layer)) _config.Layer = "Under";
        if (_config.InventoryLayer == null || _config.InventoryLayer == _config.Layer) _config.InventoryLayer = "";
        if (_config.MarkerSize < 10) _config.MarkerSize = 10;
        if (_config.MarkerSize > 48) _config.MarkerSize = 48;
        if (_config.NoteIcon < 8) _config.NoteIcon = 8;
        if (_config.NoteIcon > 48) _config.NoteIcon = 48;
        if (_config.DeathIcon < 8) _config.DeathIcon = 8;
        if (_config.DeathIcon > 64) _config.DeathIcon = 64;
        if (_config.Resolution < 1024) _config.Resolution = 1024;
        if (_config.Resolution > 4096) _config.Resolution = 4096;
        if (_config.MaxKb < 200) _config.MaxKb = 200;
        if (_config.MaxKb > 3000) _config.MaxKb = 3000;
        if (_config.DefaultZoom < 0) _config.DefaultZoom = 0;
        if (_config.DefaultZoom > LastZoom) _config.DefaultZoom = LastZoom;
    }
    #endregion

    #region Setup and zoom

    private void Init()
    {
        cmd.AddChatCommand("roundmap", this, nameof(CmdMap));
        cmd.AddConsoleCommand("roundmap.zoomin", this, nameof(ConIn));
        cmd.AddConsoleCommand("roundmap.zoomout", this, nameof(ConOut));
        cmd.AddConsoleCommand("roundmap.names", this, nameof(ConNames));
        cmd.AddConsoleCommand("roundmap.marks", this, nameof(ConMarks));
        cmd.AddConsoleCommand("roundmap.hide", this, nameof(ConHide));
        cmd.AddConsoleCommand("roundmap.open", this, nameof(ConOpen));
        LoadHidden();
    }

    private void ConHide(ConsoleSystem.Arg arg) => Hide(arg.Player());

    private void ConOpen(ConsoleSystem.Arg arg) => Reveal(arg.Player());

    /// <summary>Players who hid the map keep it hidden after a reconnect or a reload; the file only holds their ids.</summary>
    private void LoadHidden()
    {
        try
        {
            var saved = Interface.Oxide.DataFileSystem.ReadObject<List<ulong>>(HiddenFile);
            if (saved != null) foreach (var id in saved) _hidden.Add(id);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
    }

    private void SaveHidden()
    {
        try
        {
            Interface.Oxide.DataFileSystem.WriteObject(HiddenFile, new List<ulong>(_hidden));
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
    }

    private void Hide(BasePlayer player)
    {
        if (player == null || !_hidden.Add(player.userID)) return;
        SaveHidden();
        Wipe(player);
        Opener(player);
    }

    private void Reveal(BasePlayer player)
    {
        if (player == null || !_hidden.Remove(player.userID)) return;
        SaveHidden();
        Show(player);
    }

    private void ConIn(ConsoleSystem.Arg arg) => StepZoom(arg.Player(), 1);

    private void ConOut(ConsoleSystem.Arg arg) => StepZoom(arg.Player(), -1);

    private void ConNames(ConsoleSystem.Arg arg) => ToggleNames(arg.Player());

    private void ConMarks(ConsoleSystem.Arg arg) => ToggleMarks(arg.Player());

    private void ToggleNames(BasePlayer player)
    {
        if (player == null) return;
        if (!_noNames.Remove(player.userID)) _noNames.Add(player.userID);
        var id = player.userID;
        NextTick(() => Later(id));
    }

    private void ToggleMarks(BasePlayer player)
    {
        if (player == null) return;
        if (!_noMarks.Remove(player.userID)) _noMarks.Add(player.userID);
        var id = player.userID;
        NextTick(() =>
        {
            var p = BasePlayer.FindByID(id);
            if (Live(p)) SyncMarks(p, CollectWorld());
        });
    }

    private void StepZoom(BasePlayer player, int dir)
    {
        if (player == null) return;
        var step = ZoomOf(player.userID) + dir;
        if (step < 0) step = 0;
        if (step > LastZoom) step = LastZoom;
        _zoom[player.userID] = step;
        var id = player.userID;
        NextTick(() => Later(id));
    }

    private void Later(ulong id)
    {
        var player = BasePlayer.FindByID(id);
        if (player == null || !player.IsConnected) return;
        if (_hidden.Contains(id) || !_shown.Contains(id)) return;
        Aim(player);
    }

    /// <summary>Zoom or names change. Nothing is destroyed except the monument names layer when it has to go: the map, the arrow and the
    /// marks are updated in place, so the picture does not blink.</summary>
    private void Aim(BasePlayer player)
    {
        var id = player.userID;
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(id);
        _view.Remove(id);
        var c = new CuiElementContainer();
        Follow(c, player, nx, ny, zoom);
        Token(c, OnWindow(nx, zoom), OnWindow(ny, zoom), player, true);
        Dim(c, id, true);
        Seed(player, nx, ny, zoom);
        SyncSpots(c, player);
        Send(player, c);
    }

    private int ZoomOf(ulong id)
    {
        int step;
        return _zoom.TryGetValue(id, out step) ? step : _config.DefaultZoom;
    }

    private float ZoomAt(ulong id)
    {
        var step = ZoomOf(id);
        if (step <= 0) return FitSpan(_config.Size) / (float)_config.Size;
        return ZoomFactors[Mathf.Clamp(step, 0, LastZoom)];
    }

    private int FitSpan(int size)
    {
        var span = (int)(size / 1.41421356f) - 2;
        if (span < 40) return size;
        return span;
    }

    /// <summary>Screen pixels per ring.png pixel: the hole of the art is the map window minus a small overlap.</summary>
    private float Unit() => (_config.Size - Overlap) / HoleD;
    #endregion

    #region Hooks

    private void OnServerInitialized() => NextTick(Build);
    private void OnPlayerConnected(BasePlayer player) => timer.Once(2f, () => Show(player));

    private void OnPlayerDisconnected(BasePlayer player)
    {
        if (player == null) return;
        _noNames.Remove(player.userID);
        _noMarks.Remove(player.userID);
        _zoom.Remove(player.userID);
        Forget(player.userID);
    }

    private void Forget(ulong id)
    {
        _shown.Remove(id);
        _spotsOn.Remove(id);
        _marks.Remove(id);
        _view.Remove(id);
        _pin.Remove(id);
        _grid.Remove(id);
        _spotLang.Remove(id);
    }

    private void Unload()
    {
        if (_timer != null) _timer.Destroy();
        if (_markTimer != null) _markTimer.Destroy();
        foreach (var player in BasePlayer.activePlayerList)
        {
            Wipe(player);
            Kill(player, OpenName);
        }
    }
    #endregion

    #region Commands

    private void CmdMap(BasePlayer player, string command, string[] args)
    {
        if (player == null) return;
        if (args != null && args.Length > 0)
        {
            var word = args[0];
            if (word == "+" || word == "in") { StepZoom(player, 1); return; }
            if (word == "-" || word == "out") { StepZoom(player, -1); return; }
            if (word == "names") { ToggleNames(player); return; }
            if (word == "marks") { ToggleMarks(player); return; }
        }
        if (_hidden.Contains(player.userID)) Reveal(player);
        else Hide(player);
    }
    #endregion

    #region Map rendering

    private void Build()
    {
        if (TerrainMeta.Size.x < 1f) return;
        LoadArt();
        byte[] bytes = _config.Vanilla ? RenderVanilla() : null;
        if (bytes == null) bytes = RenderFallback();
        var crc = FileStorage.server.Store(bytes, FileStorage.Type.png, CommunityEntity.ServerInstance.net.ID);
        _png = crc.ToString();
        _ready = crc != 0;
        if (!_ready) return;
        BuildArrows();
        CollectSpots();
        LoadGamePhrases();
        Puts("MiniMapRound ready, " + (bytes.Length / 1024) + " KB, " + _spots.Count + " monuments, langs: " + _phrases.Count + ", vanilla render: " + (_sea != DefaultSea) + ".");
        foreach (var player in BasePlayer.activePlayerList) Show(player);
        if (_timer != null) _timer.Destroy();
        _timer = timer.Every(_config.Refresh, Refresh);
        if (_markTimer != null) _markTimer.Destroy();
        _markTimer = timer.Every(_config.MarkRefresh, RefreshMarks);
    }

    /// <summary>The same picture the in-game map is drawn from: terrain, roads, rivers, shore. No ocean margin, so it covers exactly the world.
    /// A client reads a stored file as one network message, a multi-megabyte PNG makes it disconnect on join, so the picture is a JPEG
    /// and is re-rendered smaller until it fits under the size limit.</summary>
    private byte[] RenderVanilla()
    {
        try
        {
            int width, height;
            Color background;
            var resolution = (float)_config.Resolution;
            var limit = _config.MaxKb * 1024;
            byte[] data = null;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var scale = resolution / TerrainMeta.Size.x;
                data = MapImageRenderer.Render(out width, out height, out background, scale, true, false, 0);
                if (data == null || data.Length < 1000)
                {
                    PrintWarning("The vanilla map render returned nothing, using the simple map.");
                    return null;
                }
                var culture = CultureInfo.InvariantCulture;
                _sea = background.r.ToString("0.###", culture) + " " + background.g.ToString("0.###", culture) + " " + background.b.ToString("0.###", culture) + " 1";
                if (data.Length <= limit) return data;
                Puts("Map image at " + width + " px is " + (data.Length / 1024) + " KB, over the " + _config.MaxKb + " KB limit, rendering smaller.");
                resolution *= 0.75f;
                if (resolution < 512f) break;
            }
            PrintWarning("The vanilla map image stays over the size limit, using the simple map.");
            return null;
        }
        catch (Exception ex)
        {
            PrintWarning("The vanilla map render failed (" + ex.Message + "), using the simple map.");
            return null;
        }
    }

    private byte[] RenderFallback()
    {
        _sea = DefaultSea;
        var pixels = new Color32[Res * Res];
        var wide = TerrainMeta.Size.x;
        var deep = TerrainMeta.Size.z;
        for (var y = 0; y < Res; y++)
        {
            var nz = (y + 0.5f) / Res;
            for (var x = 0; x < Res; x++)
            {
                var nx = (x + 0.5f) / Res;
                pixels[y * Res + x] = Shade(new Vector3((nx - 0.5f) * wide, 0f, (nz - 0.5f) * deep));
            }
        }
        var tex = new Texture2D(Res, Res, TextureFormat.RGB24, false);
        tex.SetPixels32(pixels);
        tex.Apply(false);
        var bytes = tex.EncodeToPNG();
        UnityEngine.Object.Destroy(tex);
        return bytes;
    }

    private Color32 Shade(Vector3 world)
    {
        var topo = TerrainMeta.TopologyMap.GetTopology(world);
        if ((topo & (Ocean | River | Lake | Offshore)) != 0) return new Color32(32, 104, 148, 255);
        var ground = TerrainMeta.HeightMap.GetHeight(world);
        var water = TerrainMeta.WaterMap.GetHeight(world);
        if (ground < water - 0.05f) return new Color32(32, 104, 148, 255);
        var kind = TerrainMeta.SplatMap.GetSplatMaxIndex(world);
        if (ground < water + 1.4f) return new Color32(198, 176, 118, 255);
        switch (kind)
        {
            case 1: return new Color32(226, 230, 232, 255);
            case 2: return new Color32(196, 168, 108, 255);
            case 3: return new Color32(128, 122, 114, 255);
            case 5: return new Color32(42, 88, 46, 255);
            case 6: return new Color32(108, 104, 96, 255);
            case 7: return new Color32(154, 142, 118, 255);
            default: return new Color32(78, 124, 58, 255);
        }
    }

    private static float NormX(BasePlayer player)
    {
        return Mathf.Clamp01(player.transform.position.x / TerrainMeta.Size.x + 0.5f);
    }

    private static float NormZ(BasePlayer player)
    {
        return Mathf.Clamp01(player.transform.position.z / TerrainMeta.Size.z + 0.5f);
    }

    /// <summary>Named monuments of this map as 0..1 positions, drawn on the map when it is zoomed in.</summary>
    private void CollectSpots()
    {
        _spots.Clear();
        var list = TerrainMeta.Path != null ? TerrainMeta.Path.Monuments : null;
        if (list == null) return;
        var wide = TerrainMeta.Size.x;
        var deep = TerrainMeta.Size.z;
        foreach (var monument in list)
        {
            if (monument == null || !monument.shouldDisplayOnMap) continue;
            var phrase = monument.displayPhrase;
            if (phrase == null) continue;
            var english = phrase.english;
            var token = phrase.token;
            if (string.IsNullOrWhiteSpace(english) && string.IsNullOrWhiteSpace(token)) continue;
            var pos = monument.transform.position;
            _spots.Add(new Spot
            {
                Token = string.IsNullOrWhiteSpace(token) ? null : token.Trim(),
                English = string.IsNullOrWhiteSpace(english) ? null : english.Trim(),
                X = Mathf.Clamp01(pos.x / wide + 0.5f),
                Y = Mathf.Clamp01(pos.z / deep + 0.5f)
            });
        }
    }

    /// <summary>Load Facepunch localization JSON from game asset bundles (same source as the client language).</summary>
    private void LoadGamePhrases()
    {
        if (_phrasesTried) return;
        _phrasesTried = true;
        try
        {
            var backend = FileSystem.Backend as AssetBundleBackend;
            if (backend == null || backend.files == null)
            {
                PrintWarning("MiniMapRound: AssetBundleBackend unavailable — monument names stay English.");
                return;
            }

            foreach (var pair in backend.files)
            {
                var path = pair.Key;
                if (path == null || !path.StartsWith("assets/localization/", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    continue;

                var slash = path.LastIndexOf('/');
                if (slash <= 0) continue;
                var prev = path.LastIndexOf('/', slash - 1);
                if (prev < 0) continue;
                var language = path.Substring(prev + 1, slash - prev - 1);
                if (string.IsNullOrEmpty(language) || language.Equals("editor", StringComparison.OrdinalIgnoreCase))
                    continue;

                var asset = pair.Value != null ? pair.Value.LoadAsset(path) as TextAsset : null;
                if (asset == null || string.IsNullOrEmpty(asset.text)) continue;

                Dictionary<string, string> tokens;
                try
                {
                    tokens = JsonConvert.DeserializeObject<Dictionary<string, string>>(asset.text);
                }
                catch
                {
                    continue;
                }
                if (tokens == null || tokens.Count == 0) continue;

                Dictionary<string, string> bag;
                if (!_phrases.TryGetValue(language, out bag))
                {
                    bag = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    _phrases[language] = bag;
                }
                foreach (var kv in tokens)
                {
                    if (string.IsNullOrEmpty(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                    bag[kv.Key] = kv.Value;
                }
            }
        }
        catch (Exception ex)
        {
            PrintWarning("MiniMapRound: failed to load game localization — " + ex.Message);
        }
    }

    private static string PlayerLanguage(BasePlayer player)
    {
        try
        {
            var conn = player != null && player.net != null ? player.net.connection : null;
            if (conn != null)
            {
                if (conn.info != null)
                {
                    var fromInfo = conn.info.GetString("global.language", null);
                    if (!string.IsNullOrWhiteSpace(fromInfo)) return fromInfo.Trim();
                }
                if (!string.IsNullOrWhiteSpace(conn.language)) return conn.language.Trim();
            }
        }
        catch
        {
            /* ignore */
        }
        return "en";
    }

    private string SpotLabel(BasePlayer player, Spot spot)
    {
        if (spot == null) return string.Empty;
        if (!_phrasesTried) LoadGamePhrases();

        string text;
        Dictionary<string, string> bag;
        var lang = PlayerLanguage(player);
        if (!string.IsNullOrEmpty(spot.Token))
        {
            if (_phrases.TryGetValue(lang, out bag) && bag.TryGetValue(spot.Token, out text) && !string.IsNullOrEmpty(text))
                return text;
            if (!lang.Equals("en", StringComparison.OrdinalIgnoreCase)
                && _phrases.TryGetValue("en", out bag) && bag.TryGetValue(spot.Token, out text) && !string.IsNullOrEmpty(text))
                return text;
        }
        return !string.IsNullOrEmpty(spot.English) ? spot.English : (spot.Token ?? string.Empty);
    }
    #endregion

    #region Heading arrow

    private static readonly float[] ArrowX = { 0f, 0.62f, 0f, -0.62f };
    private static readonly float[] ArrowY = { 0.92f, -0.78f, -0.38f, -0.78f };

    private void BuildArrows()
    {
        _arrowsReady = false;
        if (!_config.HeadingArrow) return;
        for (var i = 0; i < _arrows.Length; i++)
        {
            var png = MarkerFile(i) ?? ArrowPng(i * 22.5f);
            var crc = FileStorage.server.Store(png, FileStorage.Type.png, CommunityEntity.ServerInstance.net.ID);
            if (crc == 0) return;
            _arrows[i] = crc.ToString();
        }
        _arrowsReady = true;
    }

    /// <summary>The player marker art: marker_00.png (facing north) to marker_15.png, one per 22.5 degrees clockwise. Null when a file is missing.</summary>
    private static byte[] MarkerFile(int index)
    {
        try
        {
            var path = Path.Combine(Interface.Oxide.DataDirectory, "MiniMapRound", "marker_" + index.ToString("00") + ".png");
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            return null;
        }
    }

    private static bool InArrow(float u, float v)
    {
        var inside = false;
        for (int i = 0, j = ArrowX.Length - 1; i < ArrowX.Length; j = i++)
        {
            if ((ArrowY[i] > v) != (ArrowY[j] > v)
                && u < (ArrowX[j] - ArrowX[i]) * (v - ArrowY[i]) / (ArrowY[j] - ArrowY[i]) + ArrowX[i])
                inside = !inside;
        }
        return inside;
    }

    /// <summary>A 48 px arrow, orange with a dark outline, pointing at the heading (degrees clockwise from north).</summary>
    private static byte[] ArrowPng(float heading)
    {
        const int px = 48;
        const float fit = 0.72f;
        const float outline = 1.25f;
        var rad = heading * Mathf.Deg2Rad;
        var cos = Mathf.Cos(rad);
        var sin = Mathf.Sin(rad);
        var pixels = new Color32[px * px];
        for (var y = 0; y < px; y++)
        {
            for (var x = 0; x < px; x++)
            {
                var inner = 0;
                var outer = 0;
                for (var sy = 0; sy < 3; sy++)
                {
                    for (var sx = 0; sx < 3; sx++)
                    {
                        var u = ((x + (sx + 0.5f) / 3f) - px / 2f) / (px / 2f) / fit;
                        var v = ((y + (sy + 0.5f) / 3f) - px / 2f) / (px / 2f) / fit;
                        // Turn the sample back by the heading and test it against an arrow that points north.
                        var ru = u * cos - v * sin;
                        var rv = u * sin + v * cos;
                        if (InArrow(ru, rv)) inner++;
                        if (InArrow(ru / outline, rv / outline)) outer++;
                    }
                }
                if (outer == 0) { pixels[y * px + x] = new Color32(0, 0, 0, 0); continue; }
                var blend = Mathf.Clamp01(inner / (float)outer);
                var r = Mathf.Lerp(24f, 255f, blend);
                var g = Mathf.Lerp(24f, 158f, blend);
                var b = Mathf.Lerp(24f, 36f, blend);
                pixels[y * px + x] = new Color32((byte)r, (byte)g, (byte)b, (byte)Mathf.RoundToInt(255f * outer / 9f));
            }
        }
        var tex = new Texture2D(px, px, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.Apply(false);
        var bytes = tex.EncodeToPNG();
        UnityEngine.Object.Destroy(tex);
        return bytes;
    }

    private static int Sector(BasePlayer player)
    {
        var yaw = player.eyes != null ? player.eyes.rotation.eulerAngles.y : player.transform.eulerAngles.y;
        return Mathf.RoundToInt(yaw / 22.5f) & 15;
    }
    #endregion

    #region Drawing the map UI

    private void Show(BasePlayer player)
    {
        if (!_ready || player == null || !player.IsConnected) return;
        if (_hidden.Contains(player.userID))
        {
            Opener(player);
            return;
        }
        Kill(player, OpenName);
        Wipe(player);
        var c = new CuiElementContainer();
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(player.userID);
        Frame(c, player, nx, ny, zoom);
        Place(c, nx, ny, zoom, player);
        Send(player, c);
        _shown.Add(player.userID);
        Seed(player, nx, ny, zoom);
    }

    private int Left()
    {
        return -_config.Margin - _config.Size - _config.Shift;
    }

    private int Bottom()
    {
        return -_config.Margin - _config.Size;
    }

    private static string F(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private float RingLeft() => Left() + _config.Size / 2f - HoleX * Unit();

    private float RingTop() => -_config.Margin - _config.Size / 2f + HoleY * Unit();

    private float SlotCx(int index) => RingLeft() + (SlotX0 + SlotStep * index) * Unit();

    private float SlotCy() => RingTop() - SlotY * Unit();

    /// <summary>Rect of one of the four round wells at the bottom of the ring, anchored to the top right corner of the screen.</summary>
    private CuiRectTransformComponent Slot(int index, float extraX = 0f)
    {
        var half = SlotHit * Unit() / 2f;
        var cx = SlotCx(index);
        var cy = SlotCy();
        return new CuiRectTransformComponent
        {
            AnchorMin = "1 1",
            AnchorMax = "1 1",
            OffsetMin = F(cx - half - extraX) + " " + F(cy - half),
            OffsetMax = F(cx + half + extraX) + " " + F(cy + half)
        };
    }

    private void Frame(CuiElementContainer c, BasePlayer player, float nx, float ny, float zoom)
    {
        var size = _config.Size;
        var top = -_config.Margin;
        c.Add(new CuiPanel
        {
            Image = { Color = "0 0 0 0" },
            RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = Left() + " " + Bottom(), OffsetMax = (Left() + size) + " " + top }
        }, _config.Layer, Root);
        Disc(c);
        Sea(c);
        string min, max;
        Sheet(nx, ny, zoom, size, out min, out max);
        AddMap(c, min, max, player);
        Ring(c);
        Buttons(c, player.userID);
    }

    private static CuiElement Layer(string name, string parent)
    {
        return new CuiElement
        {
            Name = name,
            Parent = parent,
            Components =
            {
                new CuiImageComponent { Color = "0 0 0 0" },
                new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
            }
        };
    }

    /// <summary>The map picture. Its children are two layers that cover it exactly, one with monument names and one with marks,
    /// so everything moves and clips together with the picture and a tick only has to move the picture.</summary>
    private void AddMap(CuiElementContainer c, string min, string max, BasePlayer player)
    {
        c.Add(new CuiElement
        {
            Name = Map,
            Parent = Window,
            Components =
            {
                new CuiRawImageComponent { Png = _png, Color = "1 1 1 1" },
                new CuiRectTransformComponent { AnchorMin = "0.5 0.5", AnchorMax = "0.5 0.5", OffsetMin = min, OffsetMax = max }
            }
        });
        var id = player.userID;
        if (WantSpots(id))
        {
            AddSpots(c, player);
            _spotsOn.Add(id);
            _spotLang[id] = PlayerLanguage(player);
        }
        c.Add(Layer(MarksLayer, Map));
    }

    private bool WantSpots(ulong id)
    {
        return _config.ShowNames && _spots.Count > 0 && ZoomOf(id) >= NamesFromStep && !_noNames.Contains(id);
    }

    private void AddSpots(CuiElementContainer c, BasePlayer player)
    {
        c.Add(Layer(SpotsLayer, Map));
        var culture = CultureInfo.InvariantCulture;
        foreach (var spot in _spots)
        {
            var at = spot.X.ToString("0.####", culture) + " " + spot.Y.ToString("0.####", culture);
            var label = SpotLabel(player, spot);
            if (string.IsNullOrEmpty(label)) continue;
            c.Add(new CuiElement
            {
                Parent = SpotsLayer,
                Components =
                {
                    new CuiImageComponent { Color = "1 1 1 0.9" },
                    new CuiRectTransformComponent { AnchorMin = at, AnchorMax = at, OffsetMin = "-1.5 -1.5", OffsetMax = "1.5 1.5" }
                }
            });
            c.Add(new CuiElement
            {
                Parent = SpotsLayer,
                Components =
                {
                    new CuiTextComponent { Text = label, FontSize = 8, Align = TextAnchor.MiddleCenter, Color = "1 1 1 0.95" },
                    new CuiOutlineComponent { Color = "0 0 0 0.95", Distance = "0.6 0.6" },
                    new CuiRectTransformComponent { AnchorMin = at, AnchorMax = at, OffsetMin = "-50 3", OffsetMax = "50 15" }
                }
            });
        }
    }

    /// <summary>Shows or hides the monument names layer after a zoom or names change. The marks layer has to stay above it,
    /// so when the names come back the marks layer is built again in the same batch.</summary>
    private void SyncSpots(CuiElementContainer c, BasePlayer player)
    {
        var id = player.userID;
        var want = WantSpots(id);
        var lang = PlayerLanguage(player);
        string priorLang;
        var langChanged = want && _spotsOn.Contains(id)
            && _spotLang.TryGetValue(id, out priorLang) && !string.Equals(priorLang, lang, StringComparison.OrdinalIgnoreCase);
        if (langChanged)
        {
            Kill(player, SpotsLayer);
            Kill(player, MarksLayer);
            _spotsOn.Remove(id);
            _spotLang.Remove(id);
            _marks.Remove(id);
        }
        else if (want == _spotsOn.Contains(id))
        {
            return;
        }

        if (!want)
        {
            _spotsOn.Remove(id);
            _spotLang.Remove(id);
            Kill(player, SpotsLayer);
            return;
        }
        Kill(player, MarksLayer);
        AddSpots(c, player);
        _spotsOn.Add(id);
        _spotLang[id] = lang;
        c.Add(Layer(MarksLayer, Map));
        _marks.Remove(id);
        DiffMarks(c, player, CollectWorld());
    }

    private void Disc(CuiElementContainer c)
    {
        string png;
        if (_art.TryGetValue("mask", out png))
        {
            c.Add(new CuiElement
            {
                Name = Window,
                Parent = Root,
                Components =
                {
                    new CuiRawImageComponent { Png = png, Color = "1 1 1 1" },
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" },
                    new CuiMaskComponent { ShowMaskGraphic = false }
                }
            });
            return;
        }
        c.Add(new CuiElement
        {
            Name = Window,
            Parent = Root,
            Components =
            {
                new CuiImageComponent { Color = "1 1 1 1" },
                new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" },
                new CuiMaskComponent { ShowMaskGraphic = false }
            }
        });
    }

    private void Sea(CuiElementContainer c)
    {
        c.Add(new CuiPanel
        {
            Image = { Color = _sea },
            RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }
        }, Window, "RoundSea");
    }

    private void Ring(CuiElementContainer c)
    {
        string png;
        if (!_art.TryGetValue("ring", out png)) return;
        var left = RingLeft();
        var top = RingTop();
        var right = left + RingW * Unit();
        var bottom = top - RingH * Unit();
        c.Add(new CuiElement
        {
            Name = RingName,
            Parent = _config.Layer,
            Components =
            {
                new CuiRawImageComponent { Png = png, Color = "1 1 1 1" },
                new CuiRectTransformComponent { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = F(left) + " " + F(bottom), OffsetMax = F(right) + " " + F(top) }
            }
        });
    }

    private CuiRectTransformComponent CloseRect()
    {
        var half = CloseHit * Unit() / 2f;
        var cx = RingLeft() + CloseX * Unit();
        var cy = RingTop() - CloseY * Unit();
        return new CuiRectTransformComponent
        {
            AnchorMin = "1 1",
            AnchorMax = "1 1",
            OffsetMin = F(cx - half) + " " + F(cy - half),
            OffsetMax = F(cx + half) + " " + F(cy + half)
        };
    }

    /// <summary>The painted wells are the buttons: + and - for zoom, M for the monument names, and the small one on the rim hides the map.
    /// They carry no text of their own. The fourth well at the bottom shows the grid square and is not a button.</summary>
    private void Buttons(CuiElementContainer c, ulong id)
    {
        Well(c, BtnIn, "roundmap.zoomin", Slot(0));
        Well(c, BtnOut, "roundmap.zoomout", Slot(1));
        Well(c, BtnClose, "roundmap.hide", CloseRect());
        if (!_config.ShowNames) return;
        Dim(c, id, false);
        Well(c, BtnNames, "roundmap.names", Slot(2));
    }

    private void Well(CuiElementContainer c, string name, string command, CuiRectTransformComponent rect)
    {
        c.Add(new CuiElement
        {
            Name = name,
            Parent = _config.Layer,
            Components =
            {
                new CuiButtonComponent { Color = "0 0 0 0", Command = command },
                rect
            }
        });
    }

    /// <summary>The round button in the top right corner that brings the map back. Drawn only while the map is hidden.</summary>
    private void Opener(BasePlayer player)
    {
        Kill(player, OpenName);
        var size = _config.OpenSize;
        var edge = Mathf.Max(6, _config.Margin - 8);
        var min = F(-edge - size) + " " + F(-edge - size);
        var max = F(-edge) + " " + F(-edge);
        var c = new CuiElementContainer();
        string png;
        if (_art.TryGetValue("open", out png))
        {
            c.Add(new CuiElement
            {
                Name = OpenName,
                Parent = _config.Layer,
                Components =
                {
                    new CuiRawImageComponent { Png = png, Color = "1 1 1 1" },
                    new CuiRectTransformComponent { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = min, OffsetMax = max }
                }
            });
        }
        else
        {
            c.Add(new CuiPanel
            {
                Image = { Color = "0.45 0.12 0.08 1" },
                RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = min, OffsetMax = max }
            }, _config.Layer, OpenName);
        }
        c.Add(new CuiElement
        {
            Parent = OpenName,
            Components =
            {
                new CuiButtonComponent { Color = "0 0 0 0", Command = "roundmap.open" },
                new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" }
            }
        });
        Send(player, c);
    }

    /// <summary>A dark disc over the M well while the monument names are off. It is always there and only its colour changes, so a toggle does not blink.</summary>
    private void Dim(CuiElementContainer c, ulong id, bool update)
    {
        if (!_config.ShowNames) return;
        var color = _noNames.Contains(id) ? "0.03 0.02 0.01 0.66" : "0 0 0 0";
        string mask;
        ICuiComponent look = _art.TryGetValue("mask", out mask)
            ? (ICuiComponent)new CuiRawImageComponent { Png = mask, Color = color }
            : new CuiImageComponent { Color = color };
        if (update)
        {
            c.Add(new CuiElement { Name = DimName, Update = true, Components = { look } });
            return;
        }
        c.Add(new CuiElement { Name = DimName, Parent = _config.Layer, Components = { look, Slot(2) } });
    }

    private void Place(CuiElementContainer c, float nx, float ny, float zoom, BasePlayer player)
    {
        Token(c, OnWindow(nx, zoom), OnWindow(ny, zoom), player);
        GridAt(c, player);
    }

    private void Token(CuiElementContainer c, float px, float py, BasePlayer player, bool update = false)
    {
        var culture = CultureInfo.InvariantCulture;
        var spot = px.ToString("0.###", culture) + " " + py.ToString("0.###", culture);
        if (update)
        {
            // Same element, new position (and new arrow when the heading sector changed): no flicker, nothing re-sent but the numbers.
            var moved = new CuiElement { Name = Dot, Update = true };
            if (_arrowsReady) moved.Components.Add(new CuiRawImageComponent { Png = _arrows[Sector(player)], Color = "1 1 1 1" });
            var half = _arrowsReady ? _config.MarkerSize / 2f : (_art.ContainsKey("mark") ? 8 : 5);
            moved.Components.Add(new CuiRectTransformComponent { AnchorMin = spot, AnchorMax = spot, OffsetMin = F(-half) + " " + F(-half), OffsetMax = F(half) + " " + F(half) });
            c.Add(moved);
            return;
        }
        if (_arrowsReady)
        {
            c.Add(new CuiElement
            {
                Name = Dot,
                Parent = Window,
                Components =
                {
                    new CuiRawImageComponent { Png = _arrows[Sector(player)], Color = "1 1 1 1" },
                    new CuiRectTransformComponent { AnchorMin = spot, AnchorMax = spot, OffsetMin = F(-_config.MarkerSize / 2f) + " " + F(-_config.MarkerSize / 2f), OffsetMax = F(_config.MarkerSize / 2f) + " " + F(_config.MarkerSize / 2f) }
                }
            });
            return;
        }
        string png;
        if (!_art.TryGetValue("mark", out png))
        {
            c.Add(new CuiPanel
            {
                Image = { Color = "0.95 0.55 0.16 1" },
                RectTransform = { AnchorMin = spot, AnchorMax = spot, OffsetMin = "-5 -5", OffsetMax = "5 5" }
            }, Window, Dot);
            return;
        }
        c.Add(new CuiElement
        {
            Name = Dot,
            Parent = Window,
            Components =
            {
                new CuiRawImageComponent { Png = png, Color = "1 1 1 1" },
                new CuiRectTransformComponent { AnchorMin = spot, AnchorMax = spot, OffsetMin = "-8 -8", OffsetMax = "8 8" }
            }
        });
    }

    private CuiTextComponent GridText(string where)
    {
        return new CuiTextComponent
        {
            Text = where,
            FontSize = Mathf.Max(8, Mathf.RoundToInt(_config.Size * 0.058f)),
            Align = TextAnchor.MiddleCenter,
            Color = "0.97 0.89 0.72 1",
            Font = BoldFont
        };
    }

    /// <summary>The grid square of the player, bold and centred in the fourth well. The rect is wider than the well so a long name does not wrap.</summary>
    private void GridAt(CuiElementContainer c, BasePlayer player, bool update = false)
    {
        var where = MapHelper.PositionToString(player.transform.position);
        if (update)
        {
            c.Add(new CuiElement { Name = GridName, Update = true, Components = { GridText(where) } });
            return;
        }
        c.Add(new CuiElement
        {
            Name = GridName,
            Parent = _config.Layer,
            Components =
            {
                GridText(where),
                new CuiOutlineComponent { Color = "0 0 0 0.9", Distance = "0.5 0.5" },
                Slot(3, 6f)
            }
        });
    }

    /// <summary>Offset of the map picture centre in window pixels; whole pixels so a slow walk does not resend the map every second.</summary>
    private static float Centre(float n, float w, float size)
    {
        var limit = (w - size) / 2f;
        return Mathf.Round(Mathf.Clamp(w * (0.5f - n), -limit, limit));
    }

    private void Sheet(float nx, float ny, float zoom, int size, out string min, out string max)
    {
        var culture = CultureInfo.InvariantCulture;
        if (zoom <= 1f)
        {
            var span = zoom < 1f ? FitSpan(size) : size;
            var half = span / 2;
            var left = (-half).ToString(culture);
            var right = half.ToString(culture);
            min = left + " " + left;
            max = right + " " + right;
            return;
        }
        var w = size * zoom;
        var cx = Centre(nx, w, size);
        var cy = Centre(ny, w, size);
        min = (cx - w / 2f).ToString("0.#", culture) + " " + (cy - w / 2f).ToString("0.#", culture);
        max = (cx + w / 2f).ToString("0.#", culture) + " " + (cy + w / 2f).ToString("0.#", culture);
    }

    private float OnWindow(float n, float zoom)
    {
        if (zoom < 1f) return (1f - zoom) / 2f + n * zoom;
        if (zoom <= 1f) return n;
        var size = _config.Size;
        var w = size * zoom;
        var center = Centre(n, w, size);
        var point = center - w / 2f + n * w;
        return Mathf.Clamp01((point + size / 2f) / size);
    }

    private void LoadArt()
    {
        var folder = Path.Combine(Interface.Oxide.DataDirectory, "MiniMapRound");
        Keep("mask", Path.Combine(folder, "mask.png"));
        Keep("ring", Path.Combine(folder, "ring.png"));
        Keep("open", Path.Combine(folder, "open.png"));
        Keep("death", Path.Combine(folder, "death.png"));
        for (var i = 0; i < PinFiles.Length; i++) Keep("pin" + i, Path.Combine(folder, PinFiles[i] + ".png"));
        Keep("mark", Path.Combine(folder, "player.png"));
    }

    private void Keep(string key, string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            var crc = FileStorage.server.Store(File.ReadAllBytes(path), FileStorage.Type.png, CommunityEntity.ServerInstance.net.ID);
            if (crc != 0) _art[key] = crc.ToString();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
    }

    private void Refresh()
    {
        foreach (var player in BasePlayer.activePlayerList) Mark(player);
    }

    private bool Live(BasePlayer player)
    {
        if (!_ready || player == null || !player.IsConnected) return false;
        if (_hidden.Contains(player.userID)) return false;
        return _shown.Contains(player.userID);
    }

    private void Mark(BasePlayer player)
    {
        if (!Live(player)) return;
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(player.userID);
        var c = new CuiElementContainer();
        var panned = Follow(c, player, nx, ny, zoom);
        var dot = PinKey(nx, ny, zoom, player);
        var grid = MapHelper.PositionToString(player.transform.position);
        var dotMoved = panned || !SameValue(_pin, player.userID, dot);
        var gridMoved = !SameValue(_grid, player.userID, grid);
        var before = c.Count;
        // Also rebuild monument labels when the client language changes.
        SyncSpots(c, player);
        if (!dotMoved && !gridMoved && c.Count == before) return;
        if (dotMoved)
        {
            Token(c, OnWindow(nx, zoom), OnWindow(ny, zoom), player, true);
            _pin[player.userID] = dot;
        }
        if (gridMoved)
        {
            GridAt(c, player, true);
            _grid[player.userID] = grid;
        }
        Send(player, c);
    }

    private static bool SameValue(Dictionary<ulong, string> keys, ulong id, string value)
    {
        string prior;
        return keys.TryGetValue(id, out prior) && prior == value;
    }

    private void Seed(BasePlayer player, float nx, float ny, float zoom)
    {
        _pin[player.userID] = PinKey(nx, ny, zoom, player);
        _grid[player.userID] = MapHelper.PositionToString(player.transform.position);
        _view[player.userID] = ViewKey(nx, ny, zoom);
    }

    private string PinKey(float nx, float ny, float zoom, BasePlayer player)
    {
        var px = OnWindow(nx, zoom);
        var py = OnWindow(ny, zoom);
        var culture = CultureInfo.InvariantCulture;
        var key = px.ToString("0.##", culture) + " " + py.ToString("0.##", culture);
        return _arrowsReady ? key + " " + Sector(player) : key;
    }

    private string ViewKey(float nx, float ny, float zoom)
    {
        string min, max;
        Sheet(nx, ny, zoom, _config.Size, out min, out max);
        return min + max;
    }

    /// <summary>Moves the map picture under the window. It only updates the rect transform of the existing picture (no destroy, no flicker,
    /// a few bytes), also after a zoom change, because the names and marks are children layers that follow the picture.</summary>
    private bool Follow(CuiElementContainer c, BasePlayer player, float nx, float ny, float zoom)
    {
        var key = ViewKey(nx, ny, zoom);
        string prior;
        if (_view.TryGetValue(player.userID, out prior) && prior == key) return false;
        _view[player.userID] = key;
        string min, max;
        Sheet(nx, ny, zoom, _config.Size, out min, out max);
        c.Add(new CuiElement
        {
            Name = Map,
            Update = true,
            Components =
            {
                new CuiRectTransformComponent { AnchorMin = "0.5 0.5", AnchorMax = "0.5 0.5", OffsetMin = min, OffsetMax = max }
            }
        });
        return true;
    }

    private const string TwinTag = "_inv";

    private bool HasTwin() => !string.IsNullOrEmpty(_config.InventoryLayer);

    /// <summary>Sends the batch to the player. With a second layer set, the same UI goes out once more with every element name and every
    /// custom parent carrying a tag, and the layer replaced by the inventory layer. The inventory screen draws over the normal layer,
    /// so this copy is what keeps the map visible there while it stays under every other screen.</summary>
    private void Send(BasePlayer player, CuiElementContainer c)
    {
        if (c.Count == 0) return;
        var json = c.ToJson();
        CuiHelper.AddUi(player, json);
        if (HasTwin()) CuiHelper.AddUi(player, Twin(json));
    }

    private string Twin(string json)
    {
        var layer = _config.Layer;
        var second = _config.InventoryLayer;
        json = Regex.Replace(json, "\"parent\"\\s*:\\s*\"([^\"]*)\"",
            m => "\"parent\":\"" + (m.Groups[1].Value == layer ? second : m.Groups[1].Value + TwinTag) + "\"");
        return Regex.Replace(json, "\"name\"\\s*:\\s*\"([^\"]*)\"", m => "\"name\":\"" + m.Groups[1].Value + TwinTag + "\"");
    }

    private void Kill(BasePlayer player, string name)
    {
        CuiHelper.DestroyUi(player, name);
        if (HasTwin()) CuiHelper.DestroyUi(player, name + TwinTag);
    }

    private void Wipe(BasePlayer player)
    {
        if (player == null) return;
        var drawn = _shown.Contains(player.userID);
        Forget(player.userID);
        if (!drawn || !player.IsConnected) return;
        // These sit directly on the Overlay layer; everything else hangs off Root and goes with it.
        Kill(player, Root);
        Kill(player, RingName);
        Kill(player, GridName);
        Kill(player, BtnIn);
        Kill(player, BtnOut);
        Kill(player, BtnNames);
        Kill(player, BtnClose);
        Kill(player, DimName);
    }
    #endregion

    #region Marks

    private class MarkSpec
    {
        public string Key;
        public float X;
        public float Y;
        public string Color;
        public float Radius;
        public string Label;
        // Optional picture (key in _art) that stands on the point with its bottom centre, instead of the round dot.
        public string Icon;
        public float IconW;
        public float IconH;
    }

    // The five colours of the in-game map notes, by the number of the note colour: 1 yellow, 2 blue, 3 green, 4 red, 5 purple.
    private static readonly string[] PinFiles = { "pin1_yellow", "pin2_blue", "pin3_green", "pin4_red", "pin5_purple" };

    private static readonly string[] NoteColors =
    {
        "0.98 0.85 0.15 1", "0.25 0.55 0.95 1", "0.45 0.80 0.25 1", "0.90 0.22 0.20 1", "0.75 0.40 0.90 1"
    };

    private const float PinAspect = 72f / 92f;
    private const float DeathAspect = 68f / 110f;

    private void RefreshMarks()
    {
        List<MarkSpec> world = null;
        foreach (var player in BasePlayer.activePlayerList)
        {
            if (!Live(player)) continue;
            if (world == null) world = CollectWorld();
            SyncMarks(player, world);
        }
    }

    private static MarkSpec Spec(string key, float worldX, float worldZ, string color, float radius, string label)
    {
        return new MarkSpec
        {
            Key = key,
            X = Mathf.Round(Mathf.Clamp01(worldX / TerrainMeta.Size.x + 0.5f) * 10000f) / 10000f,
            Y = Mathf.Round(Mathf.Clamp01(worldZ / TerrainMeta.Size.z + 0.5f) * 10000f) / 10000f,
            Color = color,
            Radius = radius,
            Label = label ?? ""
        };
    }

    private static string Short(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, max);
    }

    private static bool EventStyle(ProtoBuf.AppMarkerType type, out string label, out string color, out float radius)
    {
        radius = 3.2f;
        switch (type)
        {
            case ProtoBuf.AppMarkerType.CargoShip: label = "Cargo ship"; color = "0.30 0.68 1 1"; return true;
            case ProtoBuf.AppMarkerType.CH47: label = "Chinook"; color = "1 0.40 0.30 1"; return true;
            case ProtoBuf.AppMarkerType.PatrolHelicopter: label = "Helicopter"; color = "1 0.22 0.22 1"; return true;
            case ProtoBuf.AppMarkerType.Crate: label = "Crate"; color = "1 0.80 0.20 1"; return true;
            case ProtoBuf.AppMarkerType.TravellingVendor: label = "Vendor"; color = "0.50 1 0.55 1"; return true;
        }
        label = "";
        color = "";
        return false;
    }

    /// <summary>Events everybody sees: the same markers the in-game map shows, read once per tick and shared by all players.</summary>
    private List<MarkSpec> CollectWorld()
    {
        var list = new List<MarkSpec>();
        if (!_config.ShowEvents) return list;
        var all = MapMarker.serverMapMarkers;
        if (all == null) return list;
        for (var i = 0; i < all.Count; i++)
        {
            var marker = all[i];
            if (marker == null || marker.IsDestroyed) continue;
            string label, color;
            float radius;
            if (!EventStyle(marker.appType, out label, out color, out radius)) continue;
            var pos = marker.transform.position;
            list.Add(Spec("e" + marker.GetInstanceID(), pos.x, pos.z, color, radius, label));
        }
        return list;
    }

    /// <summary>What only this player sees: own map notes, the death marker, pings and the team.</summary>
    private void Personal(BasePlayer player, Dictionary<string, MarkSpec> want)
    {
        if (_config.ShowNotes)
        {
            var state = player.State;
            if (state != null)
            {
                var notes = state.pointsOfInterest;
                if (notes != null)
                {
                    for (var i = 0; i < notes.Count; i++)
                    {
                        var note = notes[i];
                        if (note == null) continue;
                        var shade = Mathf.Abs(note.colourIndex) % NoteColors.Length;
                        var pin = Spec("n" + i, note.worldPosition.x, note.worldPosition.z, NoteColors[shade], 3.2f, Short(note.label, 18));
                        pin.Icon = "pin" + shade;
                        pin.IconH = _config.NoteIcon;
                        pin.IconW = _config.NoteIcon * PinAspect;
                        want["n" + i] = pin;
                    }
                }
                var death = state.deathMarker;
                if (death != null)
                {
                    var skull = Spec("death", death.worldPosition.x, death.worldPosition.z, "0.95 0.18 0.18 1", 3.4f, _art.ContainsKey("death") ? "" : "Death");
                    skull.Icon = "death";
                    skull.IconH = _config.DeathIcon;
                    skull.IconW = _config.DeathIcon * DeathAspect;
                    want["death"] = skull;
                }
                var pings = state.pings;
                if (pings != null)
                {
                    for (var i = 0; i < pings.Count; i++)
                    {
                        var ping = pings[i];
                        if (ping == null) continue;
                        want["p" + i] = Spec("p" + i, ping.worldPosition.x, ping.worldPosition.z, "1 1 1 1", 2.8f, "");
                    }
                }
            }
        }
        if (!_config.ShowTeam || player.currentTeam == 0UL) return;
        var team = RelationshipManager.ServerInstance != null ? RelationshipManager.ServerInstance.FindTeam(player.currentTeam) : null;
        if (team == null) return;
        foreach (var member in team.members)
        {
            if (member == player.userID) continue;
            var mate = BasePlayer.FindByID(member);
            if (mate == null || !mate.IsConnected || mate.IsDead()) continue;
            var pos = mate.transform.position;
            want["t" + member] = Spec("t" + member, pos.x, pos.z, "0.35 0.95 0.45 1", 3f, Short(mate.displayName, 14));
        }
    }

    private void SyncMarks(BasePlayer player, List<MarkSpec> world)
    {
        var c = new CuiElementContainer();
        DiffMarks(c, player, world);
        if (c.Count > 0) Send(player, c);
    }

    /// <summary>Compares the marks the player should see with the ones already drawn. A mark that moved only gets a new position,
    /// a new one is added, a gone one is destroyed, a mark that changed colour or text is replaced.</summary>
    private void DiffMarks(CuiElementContainer c, BasePlayer player, List<MarkSpec> world)
    {
        var id = player.userID;
        Dictionary<string, string> have;
        if (!_marks.TryGetValue(id, out have))
        {
            have = new Dictionary<string, string>();
            _marks[id] = have;
        }
        var want = new Dictionary<string, MarkSpec>();
        if (!_noMarks.Contains(id))
        {
            foreach (var spec in world) want[spec.Key] = spec;
            Personal(player, want);
        }
        List<string> gone = null;
        foreach (var pair in have)
        {
            if (want.ContainsKey(pair.Key)) continue;
            if (gone == null) gone = new List<string>();
            gone.Add(pair.Key);
        }
        if (gone != null)
        {
            foreach (var key in gone)
            {
                Kill(player, MarkPrefix + key);
                have.Remove(key);
            }
        }
        var culture = CultureInfo.InvariantCulture;
        foreach (var pair in want)
        {
            var spec = pair.Value;
            var at = spec.X.ToString("0.####", culture) + " " + spec.Y.ToString("0.####", culture);
            var style = spec.Color + "|" + spec.Radius.ToString("0.#", culture) + "|" + spec.Label + "|" + spec.Icon + "|" + spec.IconH.ToString("0.#", culture);
            string prior;
            if (have.TryGetValue(spec.Key, out prior))
            {
                var cut = prior.IndexOf('@');
                var priorAt = prior.Substring(0, cut);
                if (prior.Substring(cut + 1) == style)
                {
                    if (priorAt == at) continue;
                    c.Add(new CuiElement
                    {
                        Name = MarkPrefix + spec.Key,
                        Update = true,
                        Components = { new CuiRectTransformComponent { AnchorMin = at, AnchorMax = at, OffsetMin = "-1 -1", OffsetMax = "1 1" } }
                    });
                    have[spec.Key] = at + "@" + style;
                    continue;
                }
                Kill(player, MarkPrefix + spec.Key);
            }
            AddMark(c, spec, at);
            have[spec.Key] = at + "@" + style;
        }
    }

    private void AddMark(CuiElementContainer c, MarkSpec spec, string at)
    {
        var group = MarkPrefix + spec.Key;
        c.Add(new CuiElement
        {
            Name = group,
            Parent = MarksLayer,
            Components =
            {
                new CuiImageComponent { Color = "0 0 0 0" },
                new CuiRectTransformComponent { AnchorMin = at, AnchorMax = at, OffsetMin = "-1 -1", OffsetMax = "1 1" }
            }
        });
        var low = spec.Radius + 1.5f;
        string icon;
        if (!string.IsNullOrEmpty(spec.Icon) && _art.TryGetValue(spec.Icon, out icon))
        {
            // The sticker stands on the point: its bottom centre (the tip of the pin) is the position.
            c.Add(new CuiElement
            {
                Parent = group,
                Components =
                {
                    new CuiRawImageComponent { Png = icon, Color = "1 1 1 1" },
                    new CuiRectTransformComponent { AnchorMin = "0.5 0.5", AnchorMax = "0.5 0.5", OffsetMin = F(-spec.IconW / 2f) + " 0", OffsetMax = F(spec.IconW / 2f) + " " + F(spec.IconH) }
                }
            });
            low = spec.IconH + 1f;
        }
        else
        {
            Bead(c, group, "0.04 0.04 0.05 0.92", spec.Radius + 1.2f);
            Bead(c, group, spec.Color, spec.Radius);
        }
        if (spec.Label.Length == 0) return;
        c.Add(new CuiElement
        {
            Parent = group,
            Components =
            {
                new CuiTextComponent { Text = spec.Label, FontSize = 8, Align = TextAnchor.LowerCenter, Color = "1 1 1 1", Font = BoldFont },
                new CuiOutlineComponent { Color = "0 0 0 0.95", Distance = "0.6 0.6" },
                new CuiRectTransformComponent { AnchorMin = "0.5 0.5", AnchorMax = "0.5 0.5", OffsetMin = "-50 " + F(low), OffsetMax = "50 " + F(low + 11f) }
            }
        });
    }

    /// <summary>A round dot, the same circle picture as the map window mask, tinted.</summary>
    private void Bead(CuiElementContainer c, string parent, string color, float radius)
    {
        string mask;
        ICuiComponent look = _art.TryGetValue("mask", out mask)
            ? (ICuiComponent)new CuiRawImageComponent { Png = mask, Color = color }
            : new CuiImageComponent { Color = color };
        c.Add(new CuiElement
        {
            Parent = parent,
            Components =
            {
                look,
                new CuiRectTransformComponent { AnchorMin = "0.5 0.5", AnchorMax = "0.5 0.5", OffsetMin = F(-radius) + " " + F(-radius), OffsetMax = F(radius) + " " + F(radius) }
            }
        });
    }
    #endregion

}

// Rust builds differ: some have FileStorage.Store(data, type, entity), others StoreByCrc(entity, type, data).
// A method the game itself has always wins over these extensions, so each Rust build calls its own and the plugin compiles on both.
public static class MiniMapRoundFileStorageBridge
{
    public static uint StoreByCrc(this FileStorage fs, NetworkableId id, FileStorage.Type type, byte[] data) => fs.Store(data, type, id);
    public static uint Store(this FileStorage fs, byte[] data, FileStorage.Type type, NetworkableId id) => fs.StoreByCrc(id, type, data);
}
