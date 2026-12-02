// MiniMap Round by MixMods (mixapps.store). Licence: plugins/hud/LICENCE.txt, free to run and change on your own servers.
// Modified for rustkibitka: the map image is the vanilla Rust map render (MapImageRenderer), heading arrow, monument names,
// five zoom steps, a names toggle instead of the MixCore HUB button, buttons and ring scale with the map size.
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
[Info("MiniMapRound", "MiX apps / rustkibitka", "1.1.0")]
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
    private const string NamesBtn = "RoundNames";
    private const int Res = 512;
    private const int Pad = 14;
    private const int Key = 18;
    private const int Base = 140;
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
    private readonly Dictionary<ulong, int> _zoom = new Dictionary<ulong, int>();
    private readonly Dictionary<ulong, string> _view = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> _pin = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, string> _grid = new Dictionary<ulong, string>();
    private readonly HashSet<ulong> _shown = new HashSet<ulong>();
    private readonly Dictionary<string, string> _art = new Dictionary<string, string>();
    private readonly List<Spot> _spots = new List<Spot>();
    private readonly string[] _arrows = new string[16];
    private Timer _timer;
    private string _png = "";
    private string _sea = DefaultSea;
    private bool _ready;
    private bool _arrowsReady;

    private class Spot
    {
        public string Name;
        public float X;
        public float Y;
    }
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
        [JsonProperty("Show monument names")] public bool ShowNames = true;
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
    }

    private void ConIn(ConsoleSystem.Arg arg) => StepZoom(arg.Player(), 1);

    private void ConOut(ConsoleSystem.Arg arg) => StepZoom(arg.Player(), -1);

    private void ConNames(ConsoleSystem.Arg arg) => ToggleNames(arg.Player());

    private void ToggleNames(BasePlayer player)
    {
        if (player == null) return;
        if (!_noNames.Remove(player.userID)) _noNames.Add(player.userID);
        var id = player.userID;
        NextTick(() =>
        {
            var p = BasePlayer.FindByID(id);
            if (p != null && p.IsConnected) Show(p);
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

    private void Aim(BasePlayer player)
    {
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(player.userID);
        _view.Remove(player.userID);
        var c = new CuiElementContainer();
        Follow(c, player, nx, ny, zoom, false);
        CuiHelper.DestroyUi(player, Dot);
        CuiHelper.DestroyUi(player, GridName);
        Place(c, nx, ny, zoom, player);
        Seed(player, nx, ny, zoom);
        CuiHelper.AddUi(player, c);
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

    private float Scale() => _config.Size / (float)Base;

    private int Px(float value) => Mathf.RoundToInt(value * Scale());
    #endregion

    #region Hooks

    private void OnServerInitialized() => NextTick(Build);
    private void OnPlayerConnected(BasePlayer player) => timer.Once(2f, () => Show(player));

    private void OnPlayerDisconnected(BasePlayer player)
    {
        if (player == null) return;
        _hidden.Remove(player.userID);
        _noNames.Remove(player.userID);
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
            if (word == "names") { ToggleNames(player); return; }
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
        byte[] bytes = _config.Vanilla ? RenderVanilla() : null;
        if (bytes == null) bytes = RenderFallback();
        var crc = FileStorage.server.Store(bytes, FileStorage.Type.png, CommunityEntity.ServerInstance.net.ID);
        _png = crc.ToString();
        _ready = crc != 0;
        if (!_ready) return;
        BuildArrows();
        CollectSpots();
        Puts("MiniMapRound ready, " + (bytes.Length / 1024) + " KB, " + _spots.Count + " monuments, vanilla render: " + (_sea != DefaultSea) + ".");
        foreach (var player in BasePlayer.activePlayerList) Show(player);
        if (_timer != null) _timer.Destroy();
        _timer = timer.Every(_config.Refresh, Refresh);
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
            var name = monument.displayPhrase != null ? monument.displayPhrase.english : null;
            if (string.IsNullOrWhiteSpace(name)) continue;
            var pos = monument.transform.position;
            _spots.Add(new Spot
            {
                Name = name.Trim(),
                X = Mathf.Clamp01(pos.x / wide + 0.5f),
                Y = Mathf.Clamp01(pos.z / deep + 0.5f)
            });
        }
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
            var png = ArrowPng(i * 22.5f);
            var crc = FileStorage.server.Store(png, FileStorage.Type.png, CommunityEntity.ServerInstance.net.ID);
            if (crc == 0) return;
            _arrows[i] = crc.ToString();
        }
        _arrowsReady = true;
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
        if (!_ready || player == null || !player.IsConnected || _hidden.Contains(player.userID)) return;
        Wipe(player);
        var c = new CuiElementContainer();
        var nx = NormX(player);
        var ny = NormZ(player);
        var zoom = ZoomAt(player.userID);
        Frame(c, player, nx, ny, zoom);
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

    private void Frame(CuiElementContainer c, BasePlayer player, float nx, float ny, float zoom)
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
        AddMap(c, min, max, player.userID);
        Ring(c);
        Buttons(c, player.userID);
    }

    /// <summary>The map picture, with monument names as its children so they move and clip together with it.</summary>
    private void AddMap(CuiElementContainer c, string min, string max, ulong id)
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
        if (!_config.ShowNames || ZoomOf(id) < NamesFromStep || _noNames.Contains(id)) return;
        var culture = CultureInfo.InvariantCulture;
        foreach (var spot in _spots)
        {
            var at = spot.X.ToString("0.####", culture) + " " + spot.Y.ToString("0.####", culture);
            c.Add(new CuiElement
            {
                Parent = Map,
                Components =
                {
                    new CuiImageComponent { Color = "1 1 1 0.9" },
                    new CuiRectTransformComponent { AnchorMin = at, AnchorMax = at, OffsetMin = "-1.5 -1.5", OffsetMax = "1.5 1.5" }
                }
            });
            c.Add(new CuiElement
            {
                Parent = Map,
                Components =
                {
                    new CuiTextComponent { Text = spot.Name, FontSize = 8, Align = TextAnchor.MiddleCenter, Color = "1 1 1 0.95" },
                    new CuiOutlineComponent { Color = "0 0 0 0.95", Distance = "0.6 0.6" },
                    new CuiRectTransformComponent { AnchorMin = at, AnchorMax = at, OffsetMin = "-50 3", OffsetMax = "50 15" }
                }
            });
        }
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
        var pad = Px(Pad);
        var top = -_config.Margin + pad;
        var left = Left() - pad;
        var bottom = top - (_config.Size + pad + Px(40));
        var right = left + _config.Size + pad * 2;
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
        return Left() + Px(27 + 23 * index);
    }

    private void Buttons(CuiElementContainer c, ulong id)
    {
        var key = Px(Key);
        var top = WellTop();
        var bottom = top - key;
        Well(c, "RoundOut", "roundmap.zoomout", "-", WellLeft(0), bottom, WellLeft(0) + key, top, "0.95 0.90 0.80 1");
        Well(c, "RoundIn", "roundmap.zoomin", "+", WellLeft(2), bottom, WellLeft(2) + key, top, "0.95 0.90 0.80 1");
        if (!_config.ShowNames) return;
        var color = _noNames.Contains(id) ? "0.55 0.52 0.48 0.8" : "0.95 0.90 0.80 1";
        Well(c, NamesBtn, "roundmap.names", "Aa", WellLeft(3), bottom, WellLeft(3) + key, top, color);
    }

    private void Well(CuiElementContainer c, string name, string command, string mark, int left, int bottom, int right, int top, string color)
    {
        var min = left + " " + bottom;
        var max = right + " " + top;
        var font = mark.Length > 1 ? 9 : 12;
        c.Add(new CuiButton
        {
            Button = { Color = "0 0 0 0", Command = command },
            RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = min, OffsetMax = max },
            Text = { Text = mark, FontSize = font, Align = TextAnchor.MiddleCenter, Color = color }
        }, "Overlay", name);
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
            var half = _arrowsReady ? 11 : (_art.ContainsKey("mark") ? 8 : 5);
            moved.Components.Add(new CuiRectTransformComponent { AnchorMin = spot, AnchorMax = spot, OffsetMin = (-half) + " " + (-half), OffsetMax = half + " " + half });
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
                    new CuiRectTransformComponent { AnchorMin = spot, AnchorMax = spot, OffsetMin = "-11 -11", OffsetMax = "11 11" }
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

    private void GridAt(CuiElementContainer c, BasePlayer player, bool update = false)
    {
        var key = Px(Key);
        var top = WellTop();
        var bottom = top - key;
        var left = WellLeft(1);
        var right = left + key;
        var where = MapHelper.PositionToString(player.transform.position);
        if (update)
        {
            c.Add(new CuiElement
            {
                Name = GridName,
                Update = true,
                Components =
                {
                    new CuiTextComponent { Text = where, FontSize = 9, Align = TextAnchor.MiddleCenter, Color = "0.96 0.91 0.82 1" }
                }
            });
            return;
        }
        c.Add(new CuiLabel
        {
            Text = { Text = where, FontSize = 9, Align = TextAnchor.MiddleCenter, Color = "0.96 0.91 0.82 1" },
            RectTransform = { AnchorMin = "1 1", AnchorMax = "1 1", OffsetMin = left + " " + bottom, OffsetMax = right + " " + top }
        }, "Overlay", GridName);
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
        if (!dotMoved && !gridMoved) return;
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
        CuiHelper.AddUi(player, c);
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

    /// <summary>Moves the map picture under the window. A normal tick only updates its rect transform (no destroy, no flicker, a few bytes);
    /// after a zoom change the picture is built again because the monument names depend on the zoom step.</summary>
    private bool Follow(CuiElementContainer c, BasePlayer player, float nx, float ny, float zoom, bool update = true)
    {
        var key = ViewKey(nx, ny, zoom);
        string prior;
        if (_view.TryGetValue(player.userID, out prior) && prior == key) return false;
        _view[player.userID] = key;
        string min, max;
        Sheet(nx, ny, zoom, _config.Size, out min, out max);
        if (update)
        {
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
        CuiHelper.DestroyUi(player, Map);
        AddMap(c, min, max, player.userID);
        return true;
    }

    private void Wipe(BasePlayer player)
    {
        if (player == null) return;
        var drawn = _shown.Contains(player.userID);
        Forget(player.userID);
        if (!drawn || !player.IsConnected) return;
        // These sit directly on the Overlay layer; everything else hangs off Root and goes with it.
        CuiHelper.DestroyUi(player, Root);
        CuiHelper.DestroyUi(player, RingName);
        CuiHelper.DestroyUi(player, GridName);
        CuiHelper.DestroyUi(player, "RoundIn");
        CuiHelper.DestroyUi(player, "RoundOut");
        CuiHelper.DestroyUi(player, NamesBtn);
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
