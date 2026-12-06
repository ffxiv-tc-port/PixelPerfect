using System;
using System.Diagnostics;
using Dalamud.Bindings.ImGui;
using System.Numerics;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Dalamud.Interface.ImGuiNotification;


namespace PixelPerfect;

public partial class PixelPerfect
{
    private void DrawConfig()
    {
        DrawConfigWindows();
        SaveCheckpoint();
    }

    // 關設定視窗（X、Close、/pp、主介面按鈕）、編輯器放下端點、設定視窗開著時每 100 幀：內容有變才寫檔。
    private void SaveCheckpoint()
    {
        if (_config) _framesSinceCheck++;

        var checkpoint = SaveSchedule.IsCheckpoint(_wasConfigOpen, _config, _wasGrabbed, _grabbed, _framesSinceCheck);
        _wasConfigOpen = _config;
        _wasGrabbed = _grabbed;
        if (!checkpoint) return;

        _framesSinceCheck = 0;
        SaveIfChanged();
    }

    private void SaveIfChanged()
    {
        if (SaveSchedule.HasChanged(ConfigSnapshot(), _lastSavedSnapshot))
        {
            SaveConfig();
        }
    }

    private string ConfigSnapshot() => (_bitch ? "1" : "0") + JsonConvert.SerializeObject(_doodleBag);

    private void DrawConfigWindows()
    {
        if (_firstTime && !_bitch)
        {
            ImGui.SetNextWindowSize(Px(new Vector2(500, 500)), ImGuiCond.FirstUseEver);
            ImGui.Begin("Welcome to Pixel Perfect!".Loc(), ref _firstTime);
            ImGui.TextWrapped("Hey, and thanks for installing my plugin!".Loc());
            ImGui.Text("");
            ImGui.TextWrapped("Use the config menu, and add a doodle to get started.".Loc());
            if (ImGui.Button("Open Config".Loc()))
            {
                _config = true;
            }
            ImGui.End();
        }

        var deleteNum = -1;
        var moveNum = -1;
        var moveUp = false;

        if (_config)
        {
            var configSize = Px(new Vector2(750, 650));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, configSize);
            ImGui.SetNextWindowSize(configSize, ImGuiCond.FirstUseEver);
            ImGui.Begin("Pixel Perfect Config".Loc(), ref _config);

            ImGui.BeginTabBar("Config Tabs");

            if (ImGui.BeginTabItem("Config".Loc() + "##Doodles"))
            {
                var number2 = 0;
                ImGui.Checkbox("Hide Updates".Loc(), ref _bitch);
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Never show any messages.".Loc());
                }

                ImGui.Separator();
                foreach (var doodle in _doodleBag)
                {
                    var enabled = doodle.Enabled;
                    var combat = doodle.Combat;
                    var instance = doodle.Instance;
                    var unsheathed = doodle.Unsheathed;

                    var name = doodle.Name;
                    ImGui.Checkbox("Enable".Loc() + $" ##{number2}", ref enabled);
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip("Turn the doodle on/off entirely".Loc());
                    }

                    ImGui.SameLine();
                    ImGui.Checkbox("Combat".Loc() + $" ##{number2}", ref combat);
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip("Only show when engaged in combat".Loc());
                    }

                    ImGui.SameLine();
                    ImGui.Checkbox("Instance".Loc() + $" ##{number2}", ref instance);
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip("Only show when in an instance (a dungeon/raid etc)".Loc());
                    }

                    ImGui.SameLine();
                    ImGui.Checkbox("Unsheathed".Loc() + $" ##{number2}", ref unsheathed);
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip("Only show when your weapon is unsheathed".Loc());
                    }

                    ImGui.SameLine();
                    ImGui.PushItemWidth(Px(150));
                    // 上限是 UTF-8 位元組數：中文一字 3 位元組。
                    ImGui.InputText("Name".Loc() + $"##{number2}", ref name, 64);
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip("Name the doodle!".Loc());
                    }

                    ImGui.PopItemWidth();
                    ImGui.SameLine();
                    if (number2 > 0)
                    {
                        if (ImGui.Button($"↑##{number2}"))
                        {
                            moveNum = number2;
                            moveUp = true;
                        }

                        ImGui.SameLine();
                    }

                    if (number2 + 1 < _doodleBag.Count)
                    {
                        if (ImGui.Button($"↓##{number2}"))
                        {
                            moveNum = number2;
                        }

                        ImGui.SameLine();
                    }

                    if (ImGui.Button("Delete".Loc() + $"##{number2}"))
                    {
                        deleteNum = number2;
                    }

                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip("Delete the doodle".Loc());
                    }

                    number2++;
                    doodle.Enabled = enabled;
                    doodle.Unsheathed = unsheathed;
                    doodle.Instance = instance;
                    doodle.Combat = combat;
                    doodle.Name = name;
                }

                ImGui.Separator();
                if (ImGui.Button("Add Doodle".Loc()))
                {
                    _doodleBag.Add(new Drawing());
                }

                if (ImGui.Button("Show Editor".Loc()))
                {
                    _editor = !_editor;
                }

                ImGui.Separator();
                ImGui.TextWrapped("You can export and import your doodles to share, by using the buttons below.".Loc());
                ImGui.TextWrapped(
                    "Either export your current doodles to your clipboard, and then share the string with your friends, or import a currently copied exported string into your own doodles, by using the import button!".Loc());
                if (ImGui.Button("Export".Loc()))
                {
                    var json = JsonConvert.SerializeObject(this._doodleBag);
                    var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
                    ImGui.SetClipboardText(base64);
                    this.AddNotification("Copied to clipboard".Loc(), NotificationType.Info);
                }

                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Exports your current Doodles to your clipboard for sharing!".Loc());
                }

                ImGui.SameLine();

                if (ImGui.Button("Import from Clipboard".Loc()))
                {
                    try
                    {
                        var base64 = ImGui.GetClipboardText();
                        var jsonBytes = Convert.FromBase64String(base64);
                        var json = Encoding.UTF8.GetString(jsonBytes);
                        var bag = JsonConvert.DeserializeObject<List<Drawing>>(json);
                        if (bag != null)
                        {
                            MigrateImportedJobs(bag, JArray.Parse(json));
                        }

                        bag?.RemoveAll(d => d == null);
                        if (bag == null || bag.Count == 0)
                        {
                            this.AddNotification("No doodles found in the clipboard".Loc(), NotificationType.Error);
                        }
                        else
                        {
                            // Same bounds the doodle tab enforces; an unbounded Segments loops every frame.
                            foreach (var doodle in bag)
                            {
                                NormalizeJobs(doodle);
                                doodle.Segments = Math.Clamp(doodle.Segments, 4, 1000);
                            }

                            _doodleBag.AddRange(bag);
                            SaveConfig();
                            this.AddNotification("Imported successfully".Loc(), NotificationType.Success);
                        }
                    }
                    catch
                    {
                        this.AddNotification("Could not import".Loc(), NotificationType.Error);
                    }
                }

                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Imports your current clipboard to your Doodles!".Loc());
                }

                ImGui.EndTabItem();
            }

            var number = 0;
            _selected = -1;
            foreach (var doodle in _doodleBag)
            {
                if (ImGui.BeginTabItem($"{doodle.Name}##{number}"))
                {
                    _selected = number;

                    var type = doodle.Type;
                    var colour = doodle.Colour;
                    var north = doodle.North;
                    var thickness = doodle.Thickness;
                    var segments = doodle.Segments;
                    var vector = doodle.Vector;
                    var filled = doodle.Filled;
                    var x1 = doodle.Vector.X;
                    var z1 = doodle.Vector.Y;
                    var x2 = doodle.Vector.Z;
                    var z2 = doodle.Vector.W;
                    var zed = doodle.Zed;
                    var zedding = doodle.Zedding;
                    var radius = doodle.Radius;
                    var job = doodle.Job;
                    var jobsBool = doodle.JobsBool;
                    var offset = doodle.Offset;
                    var rotateOffset = doodle.RotateOffset;
                    var outline = doodle.Outline;
                    var outlineColour = doodle.OutlineColour;

                    ImGui.PushItemWidth(Px(300));
                    ImGui.Combo("Type".Loc() + $" ##{number}", ref type, _doodleOptions, _doodleOptions.Length);
                    ImGui.ColorEdit4("Colour".Loc() + $" ##{number}", ref colour, ImGuiColorEditFlags.NoInputs);
                    if (ImGui.TreeNode("Jobs".Loc() + $"##{number}"))
                    {
                        ImGui.Columns(6);
                        var count = Math.Min(jobsBool.Length, _doodleJobs.Length);
                        for (var loop = 0; loop < count; loop++)
                        {
                            ImGui.Checkbox($"{_doodleJobs[loop]}", ref jobsBool[loop]);

                            if (loop == 0 | loop == 4 | loop == 8 | loop == 14 | loop == 17)
                            {
                                ImGui.NextColumn();
                            }
                        }

                        ImGui.Columns(1);
                        ImGui.TreePop();
                    }

                    ImGui.InputFloat("Thickness".Loc() + $" ##{number}", ref thickness, 0.1f, 1f);

                    if (type == 0) //ring
                    {
                        ImGui.InputFloat("Radius".Loc() + $"##{number}", ref radius, 0.1f, 1f);
                        ImGui.InputInt("Segments".Loc() + $" ##{number}", ref segments, 1, 10);
                        ImGui.Checkbox("Offset".Loc() + $"##{number}", ref offset);
                        ImGui.Checkbox("Fill".Loc() + $"##{number}", ref filled);
                        ImGui.Checkbox("Z".Loc() + $"##{number}", ref zedding);
                        if (zedding)
                        {
                            ImGui.InputFloat("Z-value".Loc() + $"##{number}", ref zed, 0.01f, 0.1f);
                        }
                        if (offset)
                        {
                            ImGui.SameLine();
                            ImGui.Checkbox("Rotate".Loc() + $"##{number}", ref rotateOffset);
                            ImGui.InputFloat("Offset X".Loc() + $"##{number}", ref x1, 0.1f, 1f);
                            ImGui.InputFloat("Offset Y".Loc() + $"##{number}", ref z1, 0.1f, 1f);
                        }
                    }

                    if (type == 1) //line
                    {
                        ImGui.Checkbox("Locked North".Loc() + $" ##{number}", ref north);
                        if (ImGui.IsItemHovered())
                        {
                            ImGui.SetTooltip("Otherwise, player relative".Loc());
                        }
                        ImGui.Checkbox("Z".Loc() + $"##{number}", ref zedding);
                        if (zedding)
                        {
                            ImGui.InputFloat("Z-value".Loc() + $"##{number}", ref zed, 0.01f, 0.1f);
                        }

                        ImGui.PushItemWidth(Px(100));
                        ImGui.InputFloat($"X 1##{number}", ref x1, 0.1f, 1f);
                        ImGui.SameLine();
                        ImGui.InputFloat($"Y 1##{number}", ref z1, 0.1f, 1f);
                        ImGui.InputFloat($"X 2##{number}", ref x2, 0.1f, 1f);
                        ImGui.SameLine();
                        ImGui.InputFloat($"Y 2##{number}", ref z2, 0.1f, 1f);
                        ImGui.PopItemWidth();
                    }

                    if (type == 2) //dot
                    {
                        ImGui.InputFloat("Radius".Loc() + $"##{number}", ref radius, 0.1f, 1f);
                        ImGui.InputInt("Segments".Loc() + $" ##{number}", ref segments, 1, 10);
                        ImGui.Checkbox("Filled".Loc() + $"##{number}", ref filled);
                        ImGui.SameLine();
                        ImGui.Checkbox("Offset".Loc() + $"##{number}", ref offset);
                        ImGui.SameLine();
                        ImGui.Checkbox("Outline".Loc() + $"##{number}", ref outline);
                        if (outline)
                        {
                            ImGui.ColorEdit4("Outline Colour".Loc() + $" ##{number}", ref outlineColour,
                                ImGuiColorEditFlags.NoInputs);
                        }
                        ImGui.Checkbox("Z".Loc() + $"##{number}", ref zedding);
                        if (zedding)
                        {
                            ImGui.InputFloat("Z-value".Loc() + $"##{number}", ref zed, 0.01f, 0.1f);
                        }

                        ImGui.Checkbox("Locked North".Loc() + $" ##{number}", ref north);
                        if (ImGui.IsItemHovered())
                        {
                            ImGui.SetTooltip("Otherwise, player relative".Loc());
                        }

                        if (offset)
                        {
                            ImGui.Checkbox("Rotate offset relative to player".Loc() + $"##{number}", ref rotateOffset);
                            ImGui.InputFloat("Offset X".Loc() + $"##{number}", ref x1, 0.1f, 1f);
                            ImGui.InputFloat("Offset Y".Loc() + $"##{number}", ref z1, 0.1f, 1f);
                        }

                        if (!north)
                        {
                            ImGui.InputFloat("Offset X2".Loc() + $"##{number}", ref x2, 0.1f, 1f);
                            ImGui.InputFloat("Offset Y2".Loc() + $"##{number}", ref z2, 0.1f, 1f);
                        }
                    }

                    if (type == 3) //dashed ring
                    {
                        ImGui.InputFloat("Radius".Loc() + $"##{number}", ref radius, 0.1f, 1f);
                        ImGui.InputInt("Segments".Loc() + $" ##{number}", ref segments, 1, 10);
                        ImGui.Checkbox("Z".Loc() + $"##{number}", ref zedding);
                        if (zedding)
                        {
                            ImGui.InputFloat("Z-value".Loc() + $"##{number}", ref zed, 0.01f, 0.1f);
                        }
                        ImGui.Checkbox("Offset".Loc() + $"##{number}", ref offset);
                        if (offset)
                        {
                            ImGui.SameLine();
                            ImGui.Checkbox("Rotate".Loc() + $"##{number}", ref rotateOffset);
                            ImGui.InputFloat("Offset X".Loc() + $"##{number}", ref x1, 0.1f, 1f);
                            ImGui.InputFloat("Offset Y".Loc() + $"##{number}", ref z1, 0.1f, 1f);
                        }
                    }

                    if (type == 4) //Cone
                    {
                        if (_ot.LocalPlayer?.TargetObject != null) {
                            ImGui.Text($"{_ot.LocalPlayer.TargetObject.Position.X}");
                            ImGui.Text($"{_ot.LocalPlayer.TargetObject.Position.Z}");
                            var atan = Math.Atan2(_ot.LocalPlayer.TargetObject.Position.X - _ot.LocalPlayer.Position.X, _ot.LocalPlayer.TargetObject.Position.Z - _ot.LocalPlayer.Position.Z);
                            var degr = atan * (180 / Math.PI);
                            ImGui.Text($"{atan}");
                            ImGui.Text($"{degr}");
                        }

                        ImGui.Checkbox("Locked North".Loc() + $" ##{number}", ref north);
                        if (ImGui.IsItemHovered())
                        {
                            ImGui.SetTooltip("Otherwise, player relative".Loc());
                        }
                        ImGui.InputFloat("Radius".Loc() + $"##{number}", ref radius, 0.1f, 1f);
                        ImGui.InputInt("Degrees".Loc() + $" ##{number}", ref segments, 1, 10);
                        ImGui.Checkbox("Offset".Loc() + $"##{number}", ref offset);
                        ImGui.Checkbox("Fill".Loc() + $"##{number}", ref filled);
                        ImGui.Checkbox("Target".Loc() + $"##{number}", ref outline);
                        ImGui.Checkbox("Z".Loc() + $"##{number}", ref zedding);
                        if (zedding)
                        {
                            ImGui.InputFloat("Z-value".Loc() + $"##{number}", ref zed, 0.01f, 0.1f);
                        }
                        if (offset)
                        {
                            ImGui.SameLine();
                            ImGui.Checkbox("Rotate".Loc() + $"##{number}", ref rotateOffset);
                            ImGui.InputFloat("Offset X".Loc() + $"##{number}", ref x1, 0.1f, 1f);
                            ImGui.InputFloat("Offset Y".Loc() + $"##{number}", ref z1, 0.1f, 1f);
                        }
                    }
                    ImGui.PopItemWidth();
                    doodle.Type = type;
                    doodle.Colour = colour;
                    doodle.North = north;
                    if (thickness < 0f)
                    {
                        thickness = 0f;
                    }

                    doodle.Thickness = thickness;
                    if (segments > 1000)
                    {
                        segments = 1000;
                    }

                    if (segments < 4)
                    {
                        segments = 4;
                    }

                    doodle.Segments = segments;
                    doodle.Vector = vector;
                    doodle.Filled = filled;
                    doodle.Radius = radius;
                    doodle.Zed = zed;
                    doodle.Zedding = zedding;
                    doodle.Vector = new Vector4(x1, z1, x2, z2);
                    doodle.Job = job;
                    doodle.JobsBool = jobsBool;
                    doodle.Offset = offset;
                    doodle.RotateOffset = rotateOffset;
                    doodle.Outline = outline;
                    doodle.OutlineColour = outlineColour;

                    if (ImGui.Button("Show Editor".Loc() + $"##{number}"))
                    {
                        _editor = !_editor;
                    }

                    ImGui.EndTabItem();
                }

                number++;
            }

            ImGui.EndTabBar();

            ImGui.Separator();

            if (ImGui.Button("Close".Loc()))
            {
                SaveConfig();
                _config = false;
            }

            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Button, 0xFF000000 | 0x005E5BFF);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, 0xDD000000 | 0x005E5BFF);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, 0xAA000000 | 0x005E5BFF);

            if (ImGui.Button("Buy Haplo a Hot Chocolate".Loc()))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://ko-fi.com/haplo",
                    UseShellExecute = true
                });
            }

            ImGui.PopStyleColor(3);
            ImGui.PopStyleVar();
            ImGui.End();

            if (deleteNum != -1)
            {
                _doodleBag.RemoveAt(deleteNum);
            }

            if (moveNum == -1) return;
            var doodleA = _doodleBag[moveNum];
            _doodleBag.RemoveAt(moveNum);
            if (moveUp)
            {
                _doodleBag.Insert(moveNum - 1, doodleA);
            }
            else
            {
                _doodleBag.Insert(moveNum + 1, doodleA);
            }
        }
    }

    // 匯入不看設定版本、只看陣列長度：21 格舊字串照建構子的遷移搬位；沒有 JobsBool 鍵的 pre-v4 字串由 Job 重建。
    private static void MigrateImportedJobs(List<Drawing> bag, JArray raw)
    {
        for (var i = 0; i < bag.Count && i < raw.Count; i++)
        {
            var doodle = bag[i];
            if (doodle == null) continue;

            var hadJobsBoolKey = raw[i] is JObject obj
                                 && obj.Properties().Any(p => string.Equals(p.Name, nameof(Drawing.JobsBool), StringComparison.OrdinalIgnoreCase));
            doodle.JobsBool = JobMigration.ForImport(doodle.JobsBool, hadJobsBoolKey, doodle.Job)!;
        }
    }

    public void AddNotification(
        string message,
        NotificationType type = NotificationType.Info,
        uint durationInMs = 3000,
        string title = "PixelPerfect")
    {
        Notification notification = new()
        {
            Title = title,
            Content = message,
            Type = type,
            InitialDuration = TimeSpan.FromMilliseconds(durationInMs)
        };

        _nm.AddNotification(notification);
    }
}
