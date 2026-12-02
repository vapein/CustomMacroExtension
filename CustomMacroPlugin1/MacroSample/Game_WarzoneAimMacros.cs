using CommunityToolkit.Mvvm.ComponentModel;
using CustomMacroBase;
using CustomMacroBase.Helper.Attributes;
using CustomMacroBase.Helper.Tools.FlowManager;
using System;

namespace CustomMacroPlugin1.MacroSample
{
    partial class Game_WarzoneAimMacros
    {
        sealed class Settings : ObservableObject
        {
            private double _recoilStrength = 18;
            public double RecoilStrength
            {
                get => _recoilStrength;
                set
                {
                    var next = Math.Clamp(Math.Floor(value), 0, 60);
                    if (_recoilStrength != next)
                    {
                        _recoilStrength = next;
                        OnPropertyChanged();
                    }
                }
            }

            private double _jumpPressMs = 55;
            public double JumpPressMs
            {
                get => _jumpPressMs;
                set
                {
                    var next = Math.Clamp(Math.Floor(value), 20, 250);
                    if (_jumpPressMs != next)
                    {
                        _jumpPressMs = next;
                        OnPropertyChanged();
                    }
                }
            }

            private double _jumpIntervalMs = 180;
            public double JumpIntervalMs
            {
                get => _jumpIntervalMs;
                set
                {
                    var next = Math.Clamp(Math.Floor(value), 80, 700);
                    if (_jumpIntervalMs != next)
                    {
                        _jumpIntervalMs = next;
                        OnPropertyChanged();
                    }
                }
            }
        }

        static readonly Settings settings = new();
    }

    [SortIndex(190)]
    partial class Game_WarzoneAimMacros : MacroBase
    {
        FlowControllerV0? autoJumpFlow;

        public override void Init()
        {
            MainGate.Text = "Warzone - Aim Macros";

            MainGate.Add(CreateTVN("Universal Anti-Recoil (ADS + Fire)", true)); // [0]
            MainGate[0].AddEx(() => CreateSlider(
                0, 60, settings, nameof(settings.RecoilStrength), 1,
                sliderTextPrefix: "Downward strength: ",
                defalutValue: 18,
                sliderTextSuffix: " / 60"));

            MainGate.Add(CreateTVN("Auto-Jump (hold Cross / X)", true)); // [1]
            MainGate[1].AddEx(() => CreateSlider(
                20, 250, settings, nameof(settings.JumpPressMs), 5,
                sliderTextPrefix: "Jump press: ",
                defalutValue: 55,
                sliderTextSuffix: " ms"));
            MainGate[1].AddEx(() => CreateSlider(
                80, 700, settings, nameof(settings.JumpIntervalMs), 10,
                sliderTextPrefix: "Interval: ",
                defalutValue: 180,
                sliderTextSuffix: " ms"));
        }

        public override void UpdateState()
        {
            if (MainGate.Enable is false) { return; }

            ApplyUniversalAntiRecoil();
            ApplyAutoJump();
        }

        private void ApplyUniversalAntiRecoil()
        {
            if (!MainGate[0].Enable) { return; }

            // Require both ADS and fire to avoid adding stick input outside a gunfight.
            if (RealDS4.L2 <= 128 || RealDS4.R2 <= 128) { return; }

            int strength = (int)settings.RecoilStrength;
            if (strength <= 0) { return; }

            // DS4 stick center is 128. Positive Y moves the stick downward.
            VirtualDS4.RY = (byte)Math.Clamp(VirtualDS4.RY + strength, 0, 255);
        }

        private void ApplyAutoJump()
        {
            autoJumpFlow ??= new FlowControllerV0(
                "Warzone Auto-Jump",
                () => { VirtualDS4.Cross = false; })
            {
                new(() => { VirtualDS4.Cross = true; }, () => (int)settings.JumpPressMs),
                new(() => { VirtualDS4.Cross = false; }, () => (int)settings.JumpIntervalMs),
            };

            autoJumpFlow.Start_Condition = MainGate[1].Enable && RealDS4.Cross;
            autoJumpFlow.Stop_Condition = !MainGate[1].Enable || !RealDS4.Cross;
            autoJumpFlow.Repeat_Condition = true;
            autoJumpFlow.ExecuteMacro();
        }
    }
}
