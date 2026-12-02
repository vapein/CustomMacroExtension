using CommunityToolkit.Mvvm.ComponentModel;
using CustomMacroBase;
using CustomMacroBase.Helper.Attributes;
using System;

namespace CustomMacroPlugin1.MacroSample
{
    /// <summary>
    /// Configurable controller actions exposed through the CustomMacroExtension tree UI.
    /// Actions are opt-in; the R2 trigger gate is enabled by default.
    /// </summary>
    partial class Game_LunyxController
    {
        private sealed class ControllerSettings : ObservableObject
        {
            private double recoilStrength = 25;
            private double xAxisRecoil = 0;
            private double rapidFireInterval = 80;
            private double leftSpeed = 20;
            private double leftRadius = 0.10;
            private double leftShake = 0.00;
            private double rightSpeed = 120;
            private double rightRadius = 0.05;
            private double rightShake = 0.00;

            public double RecoilStrength { get => recoilStrength; set => SetProperty(ref recoilStrength, value); }
            public double XAxisRecoil { get => xAxisRecoil; set => SetProperty(ref xAxisRecoil, value); }
            public double RapidFireInterval { get => rapidFireInterval; set => SetProperty(ref rapidFireInterval, value); }
            public double LeftSpeed { get => leftSpeed; set => SetProperty(ref leftSpeed, value); }
            public double LeftRadius { get => leftRadius; set => SetProperty(ref leftRadius, value); }
            public double LeftShake { get => leftShake; set => SetProperty(ref leftShake, value); }
            public double RightSpeed { get => rightSpeed; set => SetProperty(ref rightSpeed, value); }
            public double RightRadius { get => rightRadius; set => SetProperty(ref rightRadius, value); }
            public double RightShake { get => rightShake; set => SetProperty(ref rightShake, value); }
        }

        private static readonly ControllerSettings Settings = new();
        private long rapidFireNextTick;
        private bool rapidFirePressed = true;
    }

    [SortIndex(210)]
    partial class Game_LunyxController : MacroBase
    {
        public override void Init()
        {
            MainGate.Text = "Lunyx Controller Engine";

            // Trigger source used by firing-dependent actions.
            MainGate.Add(CreateTVN("R2 (Gunfire)", enable: true));                    // [0]
            MainGate.Add(CreateTVN("L2R2 HairTrigger", enable: false));              // [1]
            MainGate.Add(CreateTVN("AutoSprint", enable: false));                    // [2]

            MainGate.Add(CreateTVN("Y-Axis AntiRecoil", enable: false));             // [3]
            MainGate[3].Add(CreateTVN("Invert Y-Axis", enable: false));              // [3][0]
            MainGate[3].Add(CreateTVN("Universal Recoil Strength"));                 // [3][1]
            MainGate[3][1].AddEx(() => CreateSlider(
                0, 100, Settings, nameof(Settings.RecoilStrength), 1,
                sliderTextPrefix: "strength:", defalutValue: 25, sliderTextSuffix: "units"));
            MainGate[3].Add(CreateTVN("X-Axis AntiRecoil (Gunfire)"));          // [3][2]
            MainGate[3][2].AddEx(() => CreateSlider(
                -100, 100, Settings, nameof(Settings.XAxisRecoil), 1,
                sliderTextPrefix: "strength:", defalutValue: 0, sliderTextSuffix: "units"));

            MainGate.Add(CreateTVN("RapidFire", enable: false));                     // [4]
            MainGate[4].AddEx(() => CreateSlider(
                20, 500, Settings, nameof(Settings.RapidFireInterval), 5,
                sliderTextPrefix: "interval:", defalutValue: 80, sliderTextSuffix: "ms"));

            MainGate.Add(CreateTVN("CircleShake", enable: false));                   // [5]
            MainGate[5].Add(CreateTVN("LeftStick (ADS + Gunfire)", enable: false)); // [5][0]
            MainGate[5][0].Add(CreateTVN("Test at any time", enable: false));       // [5][0][0]
            MainGate[5][0].AddEx(() => CreateSlider(
                1, 360, Settings, nameof(Settings.LeftSpeed), 1,
                sliderTextPrefix: "speed:", defalutValue: 20, sliderTextSuffix: "deg/s"));
            MainGate[5][0].AddEx(() => CreateSlider(
                0, 0.50, Settings, nameof(Settings.LeftRadius), 0.01,
                sliderTextPrefix: "radius:", defalutValue: 0.10));
            MainGate[5][0].AddEx(() => CreateSlider(
                0, 0.25, Settings, nameof(Settings.LeftShake), 0.01,
                sliderTextPrefix: "shake:", defalutValue: 0.00));

            MainGate[5].Add(CreateTVN("RightStick", enable: false));                // [5][1]
            MainGate[5][1].Add(CreateTVN("ADS", enable: true));                     // [5][1][0]
            MainGate[5][1].Add(CreateTVN("ADS + Gunfire", enable: true));            // [5][1][1]
            MainGate[5][1].Add(CreateTVN("Test at any time", enable: false));       // [5][1][2]
            MainGate[5][1].AddEx(() => CreateSlider(
                1, 360, Settings, nameof(Settings.RightSpeed), 1,
                sliderTextPrefix: "speed:", defalutValue: 120, sliderTextSuffix: "deg/s"));
            MainGate[5][1].AddEx(() => CreateSlider(
                0, 0.50, Settings, nameof(Settings.RightRadius), 0.01,
                sliderTextPrefix: "radius:", defalutValue: 0.05));
            MainGate[5][1].AddEx(() => CreateSlider(
                0, 0.25, Settings, nameof(Settings.RightShake), 0.01,
                sliderTextPrefix: "shake:", defalutValue: 0.00));
        }

        public override void UpdateState()
        {
            if (!MainGate.Enable)
                return;

            bool firing = MainGate[0].Enable && RealDS4.R2 > 0;
            bool ads = RealDS4.L2 > 0;

            // Hair-trigger converts any non-zero analogue trigger value to a full press.
            if (MainGate[1].Enable)
            {
                if (RealDS4.L2 > 0) VirtualDS4.L2 = 255;
                if (RealDS4.R2 > 0) VirtualDS4.R2 = 255;
            }

            // Sprint only while moving forward; do not force sprint while ADS.
            if (MainGate[2].Enable && RealDS4.LY < 80 && !ads)
                VirtualDS4.L3 = true;

            ApplyRapidFire(firing);
            ApplyCircleShake(ads, firing);

            // Apply recoil last so the circle pattern does not overwrite the recoil correction.
            if (MainGate[3].Enable && firing)
            {
                int direction = MainGate[3][0].Enable ? -1 : 1;
                VirtualDS4.RY = ClampByte(VirtualDS4.RY + direction * (int)Math.Round(Settings.RecoilStrength));
                VirtualDS4.RX = ClampByte(VirtualDS4.RX + (int)Math.Round(Settings.XAxisRecoil));
            }
        }

        private void ApplyRapidFire(bool firing)
        {
            if (!MainGate[4].Enable || !firing)
            {
                rapidFireNextTick = 0;
                rapidFirePressed = true;
                return;
            }

            long now = Environment.TickCount64;
            if (rapidFireNextTick == 0)
            {
                rapidFirePressed = true;
                rapidFireNextTick = now + Math.Max(20, (long)Math.Round(Settings.RapidFireInterval));
            }
            else if (now >= rapidFireNextTick)
            {
                rapidFirePressed = !rapidFirePressed;
                rapidFireNextTick = now + Math.Max(20, (long)Math.Round(Settings.RapidFireInterval));
            }

            VirtualDS4.R2 = rapidFirePressed ? (byte)255 : (byte)0;
        }

        private void ApplyCircleShake(bool ads, bool firing)
        {
            if (!MainGate[5].Enable)
                return;

            long now = Environment.TickCount64;
            double seconds = now / 1000.0;

            var leftNode = MainGate[5][0];
            bool leftTest = leftNode[0].Enable;
            if (leftNode.Enable && (leftTest || (ads && firing)))
            {
                ApplyCircle(
                    RealDS4.LX, RealDS4.LY,
                    out byte leftX, out byte leftY,
                    Settings.LeftSpeed, Settings.LeftRadius, Settings.LeftShake, seconds);
                VirtualDS4.LX = leftX;
                VirtualDS4.LY = leftY;
            }

            var rightNode = MainGate[5][1];
            bool rightTest = rightNode.Enable && rightNode[2].Enable;
            bool rightAdsOnly = rightNode.Enable && rightNode[0].Enable && ads && !firing;
            bool rightAdsAndFire = rightNode.Enable && rightNode[1].Enable && ads && firing;
            if (rightTest || rightAdsOnly || rightAdsAndFire)
            {
                ApplyCircle(
                    RealDS4.RX, RealDS4.RY,
                    out byte rightX, out byte rightY,
                    Settings.RightSpeed, Settings.RightRadius, Settings.RightShake, seconds);
                VirtualDS4.RX = rightX;
                VirtualDS4.RY = rightY;
            }
        }

        private static void ApplyCircle(
            byte baseX, byte baseY,
            out byte x, out byte y,
            double speedDegreesPerSecond, double radius, double shake, double seconds)
        {
            double angle = seconds * speedDegreesPerSecond * Math.PI / 180.0;
            double shakeAngle = seconds * 2.0 * Math.PI * 17.0;

            double offsetX = Math.Cos(angle) * radius * 127.0
                           + Math.Sin(shakeAngle) * shake * 127.0;
            double offsetY = Math.Sin(angle) * radius * 127.0
                           + Math.Cos(shakeAngle) * shake * 127.0;

            x = ClampByte((int)Math.Round(baseX + offsetX));
            y = ClampByte((int)Math.Round(baseY + offsetY));
        }

        private static byte ClampByte(int value)
        {
            return (byte)Math.Clamp(value, 0, 255);
        }
    }
}
