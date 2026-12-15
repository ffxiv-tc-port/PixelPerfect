using System;
using Dalamud.Configuration;
using Dalamud.Game;
using Dalamud.Game.ClientState;
using Dalamud.Game.Command;
using Dalamud.Game.Gui;
using Dalamud.Plugin;
using Dalamud.Bindings.ImGui;
using Num = System.Numerics;
using System.Collections.Generic;
using System.Numerics;
using Condition = Dalamud.Game.ClientState.Conditions.ConditionFlag;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;
using System.Linq;
using static System.Runtime.InteropServices.JavaScript.JSType;


namespace PixelPerfect
{
    public partial class PixelPerfect : IDalamudPlugin
    {
        public string Name => "Pixel Perfect";
        private readonly IDalamudPluginInterface _pi;
        private readonly ICommandManager _cm;
        private readonly IObjectTable _ot;
        private readonly IClientState _cs;
        private readonly IFramework _fw;
        private readonly IGameGui _gui;
        private readonly ICondition _condition;
        private readonly INotificationManager _nm;
        private readonly IPluginLog _log;
        private readonly Config _configuration;
        private bool _config;
        private bool _editor;
        private bool _firstTime;
        private bool _editorHelp;
        private int _framesSinceCheck;
        private bool _wasConfigOpen;
        private int _wasGrabbed = SaveSchedule.NotGrabbed;
        private string? _lastSavedSnapshot;
        private readonly string[] _doodleOptions;
        private readonly string[] _doodleJobs;
        private readonly uint[] _doodleJobsUint;
        private readonly List<Drawing> _doodleBag;
        private float _editorScale;
        private int _selected;
        private int _grabbed = -1;
        private bool _update;
        private bool _bitch;
        private const int Version = 7;
         
        public PixelPerfect(
            IDalamudPluginInterface pluginInterface,
            ICommandManager commandManager,
            IFramework framework,
            IGameGui gameGui,
            ICondition condition,
            INotificationManager notificationManager,
            IObjectTable objectTable,
            IClientState clientState,
            IPluginLog log
        )
        {
            Localization.Init(pluginInterface.AssemblyLocation.DirectoryName);

            _pi = pluginInterface;
            _cm = commandManager;
            _fw = framework;
            _gui = gameGui;
            _condition = condition;
            _nm = notificationManager;
            _ot = objectTable;
            _cs = clientState;
            _log = log;

            _configuration = pluginInterface.GetPluginConfig() as Config ?? new Config();
            _configuration.RestoreNullFields();
            
            _bitch= _configuration.Bitch;

            _doodleBag = _configuration.DoodleBag;
            if(_doodleBag.Count==0 ) { _firstTime = true; }

            //Update adding jobs
            if (_configuration.Version < 4)
            {
                if (!_bitch) { _update = true; }
                _configuration.Version = 4;
                foreach(var doodle in _doodleBag)
                {
                    if (doodle.Job > 0 && doodle.JobsBool != null && doodle.Job < doodle.JobsBool.Length)
                    {
                        doodle.JobsBool[0] = false;
                        doodle.JobsBool[doodle.Job] = true;
                    }
                }
                SaveConfig();
            }

            //Adding two new jobs to list
            if (_configuration.Version < 7)
            {
                if (!_bitch) { _update = true; }
                _configuration.Version = 7;
                foreach (var doodle in _doodleBag)
                {
                    // Only the 21-slot pre-7.0 layout is shifted; any other length is fixed up by NormalizeJobs.
                    if (doodle.JobsBool is not { Length: 21 }) continue;

                    doodle.JobsBool = JobMigration.MigrateJobs21To23(doodle.JobsBool);
                }
                     
                    SaveConfig();
            }

            //update popup
            if (_configuration.Version < Version)
            {
                _configuration.Version = Version;
                SaveConfig();
                if (!_bitch) { _update = true; }
            }

            _doodleOptions = new[]{ "Ring".Loc(), "Line".Loc(), "Dot".Loc(), "Dashed Ring".Loc(), "Cone".Loc() };
            _doodleJobs = new[] {
                "All".Loc(),
                "PLD", "WAR", "DRK", "GNB",
                "WHM", "SCH", "AST", "SGE",
                "MNK", "DRG", "NIN", "SAM", "RPR", "VPR",
                "BRD", "MCH", "DNC",
                "BLM", "SMN",  "RDM", "PCT",
                "BLU" };
            _doodleJobsUint = new uint[] {
                0,
                19, 21, 32, 37,
                24, 28, 33, 40,
                20, 22, 30, 34, 39,41,
                23, 31, 38,
                25, 27, 35,42,
                36 };

            foreach (var doodle in _doodleBag)
            {
                NormalizeJobs(doodle);
            }

            _lastSavedSnapshot = ConfigSnapshot();

            _editorScale = 4f;
            _selected = -1;

            pluginInterface.UiBuilder.OpenMainUi += ConfigWindow;
            pluginInterface.UiBuilder.Draw += DrawDoodles;
            pluginInterface.UiBuilder.Draw += DrawEditor;
            pluginInterface.UiBuilder.Draw += DrawConfig;
            //luginInterface.UiBuilder.OpenConfigUi += ConfigWindow;
            commandManager.AddHandler("/pp", new CommandInfo(Command)
            {
                HelpMessage = "Pixel Perfect config.".Loc()
            }) ;
        }

        private void ConfigWindow()
        {
            _config = true;
        }


        public void Dispose()
        {
            _pi.UiBuilder.Draw -= DrawConfig;
            _pi.UiBuilder.Draw -= DrawDoodles;
            _pi.UiBuilder.Draw -= DrawEditor;
            _pi.UiBuilder.OpenMainUi -= ConfigWindow;
            _cm.RemoveHandler("/pp");

            // Dispose 不保證在繪製執行緒上；Draw 已退訂，序列化仍可能撞上最後一次 Draw，失敗只記一行。
            try
            {
                SaveIfChanged();
            }
            catch (Exception ex)
            {
                _log.Information(ex, "Could not save the configuration while unloading");
            }
        }

        private void Command(string command, string arguments)
        {
             _config = !_config;
            SaveConfig();
        }

        private bool CheckJob(uint jobUint, bool[] jobList)
        {
            // 每個圖形的職業陣列都跟職業表一樣長（載入與匯入時由 NormalizeJobs 整理）。
            var check = jobList[0];
            for (var i = 0; i < jobList.Length; i++)
            {
                if (jobList[i] && _doodleJobsUint[i] == jobUint)
                {
                    check = true;
                }
            }

            return check;
        }

        // 版面常數依字級縮放（本插件用原生 ImGui.Begin，Dalamud 不會再乘 GlobalScale）。編輯器的碼對像素比例尺不經這裡。
        private static float Px(float pixels) => pixels * ImGui.GetFontSize() / 16f;

        private static Vector2 Px(Vector2 pixels) => pixels * (ImGui.GetFontSize() / 16f);

        // Resizes JobsBool to the current job list; null becomes "All" (index 0) only.
        private void NormalizeJobs(Drawing doodle)
        {
            var length = _doodleJobs.Length;
            if (doodle.JobsBool == null)
            {
                doodle.JobsBool = new bool[length];
                doodle.JobsBool[0] = true;
                return;
            }

            if (doodle.JobsBool.Length == length) return;

            var resized = new bool[length];
            Array.Copy(doodle.JobsBool, resized, Math.Min(doodle.JobsBool.Length, length));
            doodle.JobsBool = resized;
        }
        
        private void SaveConfig()
        {
            _configuration.DoodleBag = _doodleBag;
            _configuration.Bitch = _bitch;
            _pi.SavePluginConfig(_configuration);
            _lastSavedSnapshot = ConfigSnapshot();
        }
        private void DrawConeWorld(IGameObject actor, float radius, int numSegments, float thicc, uint colour, bool offset, bool rotateOffset, Vector4 off, bool north, bool fill, bool target, float zed)
        {
            if (_ot.LocalPlayer == null) return;
            
            var xOff = 0f;
            var yOff = 0f;
            if (offset)
            {
                xOff = off.X;
                yOff = off.Y;
                if (rotateOffset)
                {
                    var angle = -actor.Rotation;
                    var cosTheta = MathF.Cos(angle);
                    var sinTheta = MathF.Sin(angle);
                    xOff = cosTheta * off.X - sinTheta * off.Y;
                    yOff = sinTheta * off.X + cosTheta * off.Y;
                }

            }
            float segAng = MathF.Tau / 360;

            _gui.WorldToScreen(new Vector3(
                actor.Position.X + xOff,actor.Position.Y+zed,actor.Position.Z + yOff ), out Vector2 pos1);
            ImGui.GetWindowDrawList().PathLineTo(new Vector2(pos1.X, pos1.Y));

            int degs = 0;
            if (!north)
            {
                degs = (int)(_ot.LocalPlayer.Rotation*(180/Math.PI));
            }

            if (_ot.LocalPlayer.TargetObject != null && target)
            {
                var atan = Math.Atan2(_ot.LocalPlayer.TargetObject.Position.X - _ot.LocalPlayer.Position.X, _ot.LocalPlayer.TargetObject.Position.Z - _ot.LocalPlayer.Position.Z);
                var degr = atan * (180 / Math.PI);
                degs = (int)degr;
            }

            for (var i = 0+degs-numSegments/2; i < numSegments/2 +degs; i++)
            {
                _gui.WorldToScreen(new Vector3(
                    actor.Position.X + xOff + (radius * MathF.Sin(segAng * i)),
                    actor.Position.Y+zed,
                    actor.Position.Z + yOff + (radius * MathF.Cos(segAng * i))
                    ),
                    out Vector2 pos);
                ImGui.GetWindowDrawList().PathLineTo(new Vector2(pos.X, pos.Y));
            }
            if (fill) { ImGui.GetWindowDrawList().PathFillConvex(colour); }
            else { ImGui.GetWindowDrawList().PathStroke(colour, ImDrawFlags.Closed, thicc); }
        }
        private void DrawRingWorld(IGameObject actor, float radius, int numSegments, float thicc, uint colour, bool offset, bool rotateOffset, Vector4 off, bool fill, float zed)
        {
            var xOff = 0f;
            var yOff = 0f;
            if (offset)
            {
                xOff = off.X;
                yOff = off.Y;
                if (rotateOffset)
                {
                    var angle = -actor.Rotation;
                    var cosTheta = MathF.Cos(angle);
                    var sinTheta = MathF.Sin(angle);
                    xOff = cosTheta * off.X - sinTheta * off.Y;
                    yOff = sinTheta * off.X + cosTheta * off.Y;
                }
                
            }
            float segAng = MathF.Tau / numSegments;
            for (var i = 0; i < numSegments; i++)
            {
                _gui.WorldToScreen(new Vector3(
                    actor.Position.X + xOff + (radius * MathF.Sin(segAng * i)),
                    actor.Position.Y+zed,
                    actor.Position.Z + yOff + (radius * MathF.Cos(segAng * i))
                    ),
                    out Vector2 pos);
                ImGui.GetWindowDrawList().PathLineTo(new Vector2(pos.X, pos.Y));
            }
            if (fill) { ImGui.GetWindowDrawList().PathFillConvex(colour); }
            else { ImGui.GetWindowDrawList().PathStroke(colour, ImDrawFlags.Closed, thicc); }
           
        }

        private static void DrawRingEditor(float dX, float dY, float radius, int numSegments, float thicc, uint colour)
        {
            float segAng = MathF.Tau / numSegments;
            for (var i = 0; i < numSegments; i++)
            {
                var dX2 = dX + (radius * MathF.Sin(segAng * i));
                var dY2 = dY + (radius * MathF.Cos(segAng * i));

                ImGui.GetWindowDrawList().PathLineTo(new Vector2(dX2, dY2));
            }
            ImGui.GetWindowDrawList().PathStroke(colour, ImDrawFlags.Closed, thicc);
        }

        public static JobIds IdToJob(uint job) => job < 19 ? JobIds.OTHER : (JobIds)job;
    }



    [Serializable]
    public class Drawing
    {
        public string Name { get; set; } = "Doodle";
        public bool Enabled { get; set; } = true;
        public int Job { get; set; }
        public bool[] JobsBool { get; set; } = { true, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false,false,false };
        public int Type { get; set; } = 2;
        public Vector4 Colour { get; set; } = new(1f, 1f, 1f, 1f);
        public bool North { get; set; } = true;
        public float Thickness { get; set; } = 10f;
        public int Segments { get; set; } = 100;
        public float Radius { get; set; } = 2f;
        public Vector4 Vector { get; set; } = new( -2f, 0f, 0f, 0f);
        public bool Filled { get; set; } =  true;
        public bool Combat { get; set; }
        public bool Instance { get; set; }
        public bool Unsheathed { get; set; }
        public bool Offset { get; set; }
        public bool RotateOffset { get; set; }
        public bool Outline { get; set; }
        public Vector4 OutlineColour { get; set; } = new(1f, 1f, 1f, 1f);
        public float Zed { get; set; } = 0f;
        public bool Zedding { get; set; } = false;
    }


    public class Config : IPluginConfiguration
    {
        public int Version { get; set; } = 7;
        public bool Bitch { get; set; }
        public List<Drawing> DoodleBag { get; set; } = new();

        // 設定檔明寫 null 時，反序列化會蓋掉初始值。職業陣列的 null 由 NormalizeJobs 補。
        internal void RestoreNullFields()
        {
            DoodleBag ??= new();
            DoodleBag.RemoveAll(doodle => doodle == null);
        }
    }

    public enum JobIds : uint
    {
        OTHER = 0,
        GNB = 37,
        AST = 33,
        PLD = 19,
        WAR = 21,
        DRK = 32,
        SCH = 28,
        WHM = 24,
        BRD = 23,
        DRG = 22,
        SMN = 27,
        SAM = 34,
        BLM = 25,
        RDM = 35,
        MCH = 31,
        DNC = 38,
        NIN = 30,
        MNK = 20,
        BLU = 36,
        RPR = 39,
        SGE = 40,
        VPR=41,
        PCT=42
    }
}
