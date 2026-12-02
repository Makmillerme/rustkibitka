using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Facepunch;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins;

/// <summary>Draws a round minimap with zoom buttons in the top right of every player's screen.</summary>⁠​‌‌​‌‌​‌​‌‌​‌​​‌​‌‌‌‌​​​​‌‌​‌‌​‌​‌‌​‌‌‌‌​‌‌​​‌​​​‌‌‌​​‌‌​​‌​‌‌‌‌​‌‌​‌‌​‌​‌‌​‌​​‌​‌‌​‌‌‌​​‌‌​‌​​‌​‌‌​‌‌​‌​‌‌​​​​‌​‌‌‌​​​​​​‌​‌‌​‌​‌‌‌​​‌​​‌‌​‌‌‌‌​‌‌‌​‌​‌​‌‌​‌‌‌​​‌‌​​‌​​​​‌​‌‌‌‌​​‌‌​​​‌​​‌​‌‌‌​​​‌‌​​​​​​‌​‌‌‌​​​‌‌‌​​​⁠
[Info("MiniMapRound", "MiX apps", "1.0.8")]
[Description("A round map in the top right, with round buttons under it.")]
public class MiniMapRound : RustPlugin
{
    #region Fields

    private const string Root = "RoundRoot";
    private const string Map = "RoundMap";
    private const string Dot = "RoundDot";
    private const string GridName = "RoundGrid";
    private const string Window = "RoundWindow";
    private const string RingName = "RoundRing";
    private const int Res = 512;
    private const int Pad = 14;
    private const int Key = 18;
    private const int LastZoom = 2;
    private const int Ocean = 128;
    private const int River = 16384;
    private const int Lake = 65536;
    private const int Offshore = 262144;

    [PluginReference] private Plugin MixCore;

    private ConfigData _config;
    private readonly HashSet<ulong> _hidden = new HashSet<ulong>();
    private readonly Dictionary<ulong, int> _zoom = new Dictionary<ulong, int>();
    private readonly Dictionary<ulong, string> _view = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> _pin = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> _grid = new Dictionary<ulong, string>();
    private readonly HashSet<ulong> _shown = new HashSet<ulong>();
    private readonly Dictionary<string, string> _art = new Dictionary<string, string>();
    private Timer _timer;
    private string _png = "";
    private bool _ready;
    #endregion

    #region Config

    private class ConfigData
    {
        [JsonProperty("Map size")] public int Size = 140;
        [JsonProperty("Margin")] public int Margin = 16;
        [JsonProperty("Left shift")] public int Shift = 0;
        [JsonProperty("Show the HUB button")] public bool ShowHubButton = true;
        [JsonProperty("HUB button command")] public string HubCommand = "mixcore.hud open";
        [JsonProperty("Refresh seconds")] public float Refresh = 2f;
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
        if (_config.Refresh < 1f) _config.Refresh = 1f;
    }
    #endregion

    #region Setup and zoom

    private void Init()
    {
        cmd.AddChatCommand("roundmap", this, nameof(CmdMap));
        cmd.AddConsoleCommand("roundmap.zoomin", this, nameof(ConIn));
        cmd.AddConsoleCommand("roundmap.zoomout", this, nameof(ConOut));
    }

    private void ConIn(ConsoleSystem.Arg arg) => StepZoom(arg.Player(), 1);

    private void ConOut(ConsoleSystem.Arg arg) => StepZoom(arg.Player(), -1);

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

    private void Aim(BasePlayer player)
    {
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(player.userID);
        _view.Remove(player.userID);
        var c = new CuiElementContainer();
        Follow(c, player, nx, ny, zoom);
        CuiHelper.DestroyUi(player, Dot);
        CuiHelper.DestroyUi(player, GridName);
        Place(c, nx, ny, zoom, player);
        Seed(player, nx, ny, zoom);
        CuiHelper.AddUi(player, c);
    }

    private int ZoomOf(ulong id)
    {
        int step;
        return _zoom.TryGetValue(id, out step) ? step : 0;
    }

    private float ZoomAt(ulong id)
    {
        var step = ZoomOf(id);
        if (step <= 0) return FitSpan(_config.Size) / (float)_config.Size;
        if (step == 1) return 2f;
        return 4f;
    }

    private int FitSpan(int size)
    {
        var span = (int)(size / 1.41421356f) - 2;
        if (span < 40) return size;
        return span;
    }
    #endregion

    #region Hooks

    private void OnServerInitialized() => NextTick(Build);
    private void OnPlayerConnected(BasePlayer player) => timer.Once(2f, () => Show(player));

    private void OnPlayerDisconnected(BasePlayer player)
    {
        if (player == null) return;
        _hidden.Remove(player.userID);
        _zoom.Remove(player.userID);
        Forget(player.userID);
    }

    private void Forget(ulong id)
    {
        _shown.Remove(id);
        _view.Remove(id);
        _pin.Remove(id);
        _grid.Remove(id);
    }

    private void Unload()
    {
        if (_timer != null) _timer.Destroy();
        foreach (var player in BasePlayer.activePlayerList) Wipe(player);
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
        }
        // Remove doubles as the "was it hidden" test, so the toggle needs one set lookup instead of two.
        if (_hidden.Remove(player.userID))
        {
            Show(player);
            return;
        }
        _hidden.Add(player.userID);
        Wipe(player);
    }
    #endregion

    #region Map rendering

    private void Build()
    {
        if (TerrainMeta.Size.x < 1f) return;
        LoadArt();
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
        var crc = FileStorage.server.Store(bytes, FileStorage.Type.png, CommunityEntity.ServerInstance.net.ID);
        _png = crc.ToString();
        _ready = crc != 0;
        if (!_ready) return;
        Puts("MiniMapRound ready, " + Res + " px.");
        foreach (var player in BasePlayer.activePlayerList) Show(player);
        _timer = timer.Every(_config.Refresh, Refresh);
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
    #endregion

    #region Drawing the map UI

    private void Show(BasePlayer player)
    {
        if (!_ready || player == null || !player.IsConnected || _hidden.Contains(player.userID)) return;
        Wipe(player);
        var c = new CuiElementContainer();
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(player.userID);
        Frame(c, nx, ny, zoom);
        Place(c, nx, ny, zoom, player);
        CuiHelper.AddUi(player, c);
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

    private void Frame(CuiElementContainer c, float nx, float ny, float zoom)
    {
        var size = _config.Size;
        var top = -_config.Margin;
        c.Add(new CuiPanel
        {
            Image = { Color = "0 0 0 0" },
            RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = Left() + " " + Bottom(), OffsetMax = (Left() + size) + " " + top }
        }, "Overlay", Root);
        Disc(c);
        Sea(c);
        string min, max;
        Sheet(nx, ny, zoom, size, out min, out max);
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
        Ring(c);
        Buttons(c);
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
            Image = { Color = "0.125 0.408 0.580 1" },
            RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }
        }, Window, "RoundSea");
    }

    private void Ring(CuiElementContainer c)
    {
        string png;
        if (!_art.TryGetValue("ring", out png)) return;
        var top = -_config.Margin + Pad;
        var left = Left() - Pad;
        var bottom = top - (_config.Size + Pad + 40);
        var right = left + _config.Size + Pad * 2;
        c.Add(new CuiElement
        {
            Name = RingName,
            Parent = "Overlay",
            Components =
            {
                new CuiRawImageComponent { Png = png, Color = "1 1 1 1" },
                new CuiRectTransformComponent { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = left + " " + bottom, OffsetMax = right + " " + top }
            }
        });
    }

    private int WellTop()
    {
        return Bottom() - 1;
    }

    private int WellLeft(int index)
    {
        var x = 27;
        if (index == 1) x = 50;
        if (index == 2) x = 73;
        if (index == 3) x = 96;
        return Left() + x;
    }

    private void Buttons(CuiElementContainer c)
    {
        var top = WellTop();
        var bottom = top - Key;
        Well(c, "RoundOut", "roundmap.zoomout", "-", WellLeft(0), bottom, WellLeft(0) + Key, top);
        Well(c, "RoundIn", "roundmap.zoomin", "+", WellLeft(2), bottom, WellLeft(2) + Key, top);
        if (!HubWanted()) return;
        Well(c, "RoundHub", _config.HubCommand, "HUB", WellLeft(3), bottom, WellLeft(3) + Key, top);
    }

    private bool HubWanted()
    {
        var command = _config.HubCommand;
        if (!_config.ShowHubButton || string.IsNullOrWhiteSpace(command)) return false;
        if (!command.StartsWith("mixcore.", StringComparison.OrdinalIgnoreCase)) return true;
        return MixCore != null && MixCore.IsLoaded;
    }

    private void Well(CuiElementContainer c, string name, string command, string mark, int left, int bottom, int right, int top)
    {
        var min = left + " " + bottom;
        var max = right + " " + top;
        var font = mark.Length > 1 ? 8 : 12;
        c.Add(new CuiButton
        {
            Button = { Color = "0 0 0 0", Command = command },
            RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = min, OffsetMax = max },
            Text = { Text = mark, FontSize = font, Align = TextAnchor.MiddleCenter, Color = "0.95 0.90 0.80 1" }
        }, "Overlay", name);
    }

    private void Place(CuiElementContainer c, float nx, float ny, float zoom, BasePlayer player)
    {
        Token(c, OnWindow(nx, zoom), OnWindow(ny, zoom));
        GridAt(c, player);
    }

    private void Token(CuiElementContainer c, float px, float py)
    {
        var culture = CultureInfo.InvariantCulture;
        var spot = px.ToString("0.###", culture) + " " + py.ToString("0.###", culture);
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

    private void GridAt(CuiElementContainer c, BasePlayer player)
    {
        var top = WellTop();
        var bottom = top - Key;
        var left = WellLeft(1);
        var right = left + Key;
        var where = MapHelper.PositionToString(player.transform.position);
        c.Add(new CuiLabel
        {
            Text = { Text = where, FontSize = 9, Align = TextAnchor.MiddleCenter, Color = "0.96 0.91 0.82 1" },
            RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = left + " " + bottom, OffsetMax = right + " " + top }
        }, "Overlay", GridName);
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
        var limit = (w - size) / 2f;
        var cx = Mathf.Clamp(w * (0.5f - nx), -limit, limit);
        var cy = Mathf.Clamp(w * (0.5f - ny), -limit, limit);
        min = (cx - w / 2f).ToString("0.#", culture) + " " + (cy - w / 2f).ToString("0.#", culture);
        max = (cx + w / 2f).ToString("0.#", culture) + " " + (cy + w / 2f).ToString("0.#", culture);
    }

    private float OnWindow(float n, float zoom)
    {
        if (zoom < 1f) return (1f - zoom) / 2f + n * zoom;
        if (zoom <= 1f) return n;
        var size = _config.Size;
        var w = size * zoom;
        var limit = (w - size) / 2f;
        var center = Mathf.Clamp(w * (0.5f - n), -limit, limit);
        var point = center - w / 2f + n * w;
        return Mathf.Clamp01((point + size / 2f) / size);
    }

    private void LoadArt()
    {
        var folder = Path.Combine(Interface.Oxide.DataDirectory, "MiniMapRound");
        Keep("mask", Path.Combine(folder, "mask.png"));
        Keep("ring", Path.Combine(folder, "ring.png"));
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
        var dot = PinKey(nx, ny, zoom);
        var grid = MapHelper.PositionToString(player.transform.position);
        var dotMoved = panned || !SameValue(_pin, player.userID, dot);
        var gridMoved = !SameValue(_grid, player.userID, grid);
        if (!dotMoved && !gridMoved) return;
        if (dotMoved)
        {
            CuiHelper.DestroyUi(player, Dot);
            Token(c, OnWindow(nx, zoom), OnWindow(ny, zoom));
            _pin[player.userID] = dot;
        }
        if (gridMoved)
        {
            CuiHelper.DestroyUi(player, GridName);
            GridAt(c, player);
            _grid[player.userID] = grid;
        }
        CuiHelper.AddUi(player, c);
    }

    private static bool SameValue(Dictionary<ulong, string> keys, ulong id, string value)
    {
        string prior;
        return keys.TryGetValue(id, out prior) && prior == value;
    }

    private void Seed(BasePlayer player, float nx, float ny, float zoom)
    {
        _pin[player.userID] = PinKey(nx, ny, zoom);
        _grid[player.userID] = MapHelper.PositionToString(player.transform.position);
        _view[player.userID] = ViewKey(nx, ny, zoom);
    }

    private string PinKey(float nx, float ny, float zoom)
    {
        var px = OnWindow(nx, zoom);
        var py = OnWindow(ny, zoom);
        var culture = CultureInfo.InvariantCulture;
        return px.ToString("0.##", culture) + py.ToString("0.##", culture);
    }

    private string ViewKey(float nx, float ny, float zoom)
    {
        string min, max;
        Sheet(nx, ny, zoom, _config.Size, out min, out max);
        return min + max;
    }

    private bool Follow(CuiElementContainer c, BasePlayer player, float nx, float ny, float zoom)
    {
        var key = ViewKey(nx, ny, zoom);
        string prior;
        if (_view.TryGetValue(player.userID, out prior) && prior == key) return false;
        _view[player.userID] = key;
        string min, max;
        Sheet(nx, ny, zoom, _config.Size, out min, out max);
        CuiHelper.DestroyUi(player, Map);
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
        return true;
    }

    private void Wipe(BasePlayer player)
    {
        if (player == null) return;
        var drawn = _shown.Contains(player.userID);
        Forget(player.userID);
        if (!drawn || !player.IsConnected) return;
        // These six sit directly on the Overlay layer; everything else hangs off Root and goes with it.
        CuiHelper.DestroyUi(player, Root);
        CuiHelper.DestroyUi(player, RingName);
        CuiHelper.DestroyUi(player, GridName);
        CuiHelper.DestroyUi(player, "RoundIn");
        CuiHelper.DestroyUi(player, "RoundOut");
        CuiHelper.DestroyUi(player, "RoundHub");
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
