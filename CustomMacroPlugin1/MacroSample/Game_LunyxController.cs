using CommunityToolkit.Mvvm.ComponentModel;
using CustomMacroBase;
using CustomMacroBase.Helper.Attributes;
using System;

namespace CustomMacroPlugin1.MacroSample
{
    /// <summary>
    /// Optional controller adjustments exposed through the CustomMacroExtension tree.
    /// This class only edits the virtual controller state; it does not access processes,
    /// memory, files, network services, drivers, or anti-cheat components.
    /// </summary>
    partial class Game_LunyxController
    {
        private sealed class ControllerSettings : ObservableObject
        {
            private double recoilStrength = 25;
            private double xAxisRecoil;
            private double rapidFireInterval = 80;
            private double leftSpeed = 20;
            private double leftRadius = 0.10;
            private double leftShake;
            private double rightSpeed = 120;
            private double rightRadius = 0.05;
            private double rightShake;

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
        private const int DefaultTriggerThreshold = 0;
        private const int ForwardMovementThreshold = 80;
        private const int StickCenter = 128;
        private const double StickScale = 127.0;
        private const double ShakeFrequencyHz = 17.0;

        public override void Init()
        {
            MainGate.Text = "Lunyx Controller Engine";

            // Shared trigger gate for firing-dependent features.
            MainGate.Add(CreateTVN("R2 (Gunfire)", enable: true));              // [0]
            MainGate.Add(CreateTVN("L2R2 HairTrigger", enable: false));        // [1]
            MainGate.Add(CreateTVN("AutoSprint", enable: false));               // [2]

            MainGate.Add(CreateTVN("Y-Axis AntiRecoil", enable: false));       // [3]
            MainGate[3].Add(CreateTVN("Invert Y-Axis", enable: false));         // [3][0]
            MainGate[3].Add(CreateTVN("Universal Recoil Strength"));            // [3][1]
            MainGate[3][1].AddEx(() => CreateSlider(
                0, 100, Settings, nameof(Settings.RecoilStrength), 1,
                sliderTextPrefix: "strength:", defalutValue: 25,
                sliderTextSuffix: "units"));

            MainGate[3].Add(CreateTVN("X-Axis AntiRecoil (Gunfire)", enable: false)); // [3][2]
            MainGate[3][2].AddEx(() => CreateSlider(
                -100, 100, Settings, nameof(Settings.XAxisRecoil), 1,
                sliderTextPrefix: "strength:", defalutValue: 0,
                sliderTextSuffix: "units"));

            MainGate.Add(CreateTVN("RapidFire", enable: false));                // [4]
            MainGate[4].AddEx(() => CreateSlider(
                20, 500, Settings, nameof(Settings.RapidFireInterval), 5,
                sliderTextPrefix: "interval:", defalutValue: 80,
                sliderTextSuffix: "ms"));

            MainGate.Add(CreateTVN("CircleShake", enable: false));             // [5]
            MainGate[5].Add(CreateTVN("LeftStick (ADS + Gunfire)", enable: false)); // [5][0]
            MainGate[5][0].Add(CreateTVN("Test at any time", enable: false));  // [5][0][0]
            MainGate[5][0].AddEx(() => CreateSlider(
                1, 360, Settings, nameof(Settings.LeftSpeed), 1,
                sliderTextPrefix: "speed:", defalutValue: 20,
                sliderTextSuffix: "deg/s"));
            MainGate[5][0].AddEx(() => CreateSlider(
                0, 0.50, Settings, nameof(Settings.LeftRadius), 0.01,
                sliderTextPrefix: "radius:", defalutValue: 0.10));
            MainGate[5][0].AddEx(() => CreateSlider(
                0, 0.25, Settings, nameof(Settings.LeftShake), 0.01,
                sliderTextPrefix: "shake:", defalutValue: 0.00));

            MainGate[5].Add(CreateTVN("RightStick", enable: false));           // [5][1]
            MainGate[5][1].Add(CreateTVN("ADS", enable: true));                // [5][1][0]
            MainGate[5][1].Add(CreateTVN("ADS + Gunfire", enable: true));      // [5][1][1]
            MainGate[5][1].Add(CreateTVN("Test at any time", enable: false)); // [5][1][2]
            MainGate[5][1].AddEx(() => CreateSlider(
                1, 360, Settings, nameof(Settings.RightSpeed), 1,
                sliderTextPrefix: "speed:", defalutValue: 120,
                sliderTextSuffix: "deg/s"));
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
            {
                ResetRapidFire();
                return;
            }

            bool ads = RealDS4.L2 > DefaultTriggerThreshold;
            bool firing = MainGate[0].Enable && RealDS4.R2 > DefaultTriggerThreshold;

            ApplyHairTrigger();
            ApplyAutoSprint(ads);
            ApplyRapidFire(firing);
            ApplyCircleShake(ads, firing);
            ApplyAntiRecoil(firing);
        }

        private void ApplyHairTrigger()
        {
            if (!MainGate[1].Enable)
                return;

            if (RealDS4.L2 > DefaultTriggerThreshold)
                VirtualDS4.L2 = byte.MaxValue;

            if (RealDS4.R2 > DefaultTriggerThreshold)
                VirtualDS4.R2 = byte.MaxValue;
        }

        private void ApplyAutoSprint(bool ads)
        {
            // DS4 Y is an unsigned axis: values below center indicate forward movement.
            if (MainGate[2].Enable && RealDS4.LY < ForwardMovementThreshold && !ads)
                VirtualDS4.L3 = true;
        }

        private void ApplyRapidFire(bool firing)
        {
            if (!MainGate[4].Enable || !firing)
            {
                ResetRapidFire();
                return;
            }

            long now = Environment.TickCount64;
            long interval = Math.Clamp(
                (long)Math.Round(Settings.RapidFireInterval),
                20L,
                500L);

            if (rapidFireNextTick == 0)
            {
                rapidFirePressed = true;
                rapidFireNextTick = now + interval;
            }
            else if (now >= rapidFireNextTick)
            {
                // Advance by whole intervals to avoid accumulating frame-time drift.
                long elapsedIntervals = 1 + ((now - rapidFireNextTick) / interval);
                if ((elapsedIntervals & 1L) != 0)
                    rapidFirePressed = !rapidFirePressed;

                rapidFireNextTick += elapsedIntervals * interval;
            }

            VirtualDS4.R2 = rapidFirePressed ? byte.MaxValue : (byte)0;
        }

        private void ResetRapidFire()
        {
            rapidFireNextTick = 0;
            rapidFirePressed = true;
        }

        private void ApplyAntiRecoil(bool firing)
        {
            if (!firing || !MainGate[3].Enable)
                return;

            if (MainGate[3][1].Enable)
            {
                int direction = MainGate[3][0].Enable ? -1 : 1;
                int yOffset = direction * (int)Math.Round(Settings.RecoilStrength);
                VirtualDS4.RY = ClampAxis(VirtualDS4.RY + yOffset);
            }

            // The X-axis feature is independently switchable; it no longer applies
            // merely because the parent Y-axis AntiRecoil node is enabled.
            if (MainGate[3][2].Enable)
            {
                int xOffset = (int)Math.Round(Settings.XAxisRecoil);
                VirtualDS4.RX = ClampAxis(VirtualDS4.RX + xOffset);
            }
        }

        private void ApplyCircleShake(bool ads, bool firing)
        {
            if (!MainGate[5].Enable)
                return;

            double elapsedSeconds = Environment.TickCount64 / 1000.0;

            var leftNode = MainGate[5][0];
            bool leftTest = leftNode[0].Enable;
            bool leftActive = leftNode.Enable && (leftTest || (ads && firing));

            if (leftActive)
            {
                ApplyCircleOffset(
                    RealDS4.LX, RealDS4.LY,
                    out byte x, out byte y,
                    Settings.LeftSpeed, Settings.LeftRadius,
                    Settings.LeftShake, elapsedSeconds);

                VirtualDS4.LX = x;
                VirtualDS4.LY = y;
            }

            var rightNode = MainGate[5][1];
            bool rightEnabled = rightNode.Enable;
            bool rightTest = rightEnabled && rightNode[2].Enable;
            bool rightAdsOnly = rightEnabled && rightNode[0].Enable && ads && !firing;
            bool rightAdsAndFire = rightEnabled && rightNode[1].Enable && ads && firing;

            if (rightTest || rightAdsOnly || rightAdsAndFire)
            {
                ApplyCircleOffset(
                    RealDS4.RX, RealDS4.RY,
                    out byte x, out byte y,
                    Settings.RightSpeed, Settings.RightRadius,
                    Settings.RightShake, elapsedSeconds);

                VirtualDS4.RX = x;
                VirtualDS4.RY = y;
            }
        }

        private static void ApplyCircleOffset(
            byte baseX,
            byte baseY,
            out byte x,
            out byte y,
            double speedDegreesPerSecond,
            double radius,
            double shake,
            double elapsedSeconds)
        {
            double angle = elapsedSeconds * speedDegreesPerSecond * Math.PI / 180.0;
            double shakeAngle = elapsedSeconds * 2.0 * Math.PI * ShakeFrequencyHz;

            double offsetX =
                Math.Cos(angle) * radius * StickScale +
                Math.Sin(shakeAngle) * shake * StickScale;

            double offsetY =
                Math.Sin(angle) * radius * StickScale +
                Math.Cos(shakeAngle) * shake * StickScale;

            x = ClampAxis(baseX + offsetX);
            y = ClampAxis(baseY + offsetY);
        }

        private static byte ClampAxis(double value)
        {
            return (byte)Math.Clamp((int)Math.Round(value), 0, byte.MaxValue);
        }
    }
}
