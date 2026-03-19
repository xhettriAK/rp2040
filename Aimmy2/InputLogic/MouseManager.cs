using Discord2.Class;
using Discord2.MouseMovementLibraries.GHubSupport;
using Discord2.MouseMovementLibraries.RP2040Support;
using Discord2.MouseMovementLibraries.RazerSupport;
using Discord2.MouseMovementLibraries.SendInputSupport;
using Discord2.WinformsReplacement;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Discord2.InputLogic
{
    // #region agent log
    internal static class DebugLog7c0051
    {
        public static void L(string h, string loc, string msg, string d)
        {
            try { System.IO.File.AppendAllText(@"c:\Users\RYET\Documents\NOW\Aimmy-CUDA-2.2.0\Aimmy2\debug-7c0051.log", "{\"sessionId\":\"7c0051\",\"hypothesisId\":\"" + h + "\",\"location\":\"" + loc + "\",\"message\":\"" + msg + "\",\"data\":" + d + ",\"timestamp\":" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + "}\n"); } catch { }
        }
        public static string N(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    // #endregion

    internal class MouseManager
    {
        private static readonly double ScreenWidth = WinAPICaller.ScreenWidth;
        private static readonly double ScreenHeight = WinAPICaller.ScreenHeight;

        private static DateTime LastClickTime = DateTime.MinValue;
        private static int LastAntiRecoilClickTime = 0;

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private static double previousX = 0;
        private static double previousY = 0;
        public static double smoothingFactor = 0.5;
        public static bool IsEMASmoothingEnabled = false;

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, int dwExtraInfo);

        private static Random MouseRandom = new();

        private static Point CubicBezier(Point start, Point end, Point control1, Point control2, double t)
        {
            double u = 1 - t;
            double tt = t * t;
            double uu = u * u;
            double uuu = uu * u;
            double ttt = tt * t;

            double x = uuu * start.X + 3 * uu * t * control1.X + 3 * u * tt * control2.X + ttt * end.X;
            double y = uuu * start.Y + 3 * uu * t * control1.Y + 3 * u * tt * control2.Y + ttt * end.Y;

            if (IsEMASmoothingEnabled)
            {
                x = EmaSmoothing(previousX, x, smoothingFactor);
                y = EmaSmoothing(previousY, y, smoothingFactor);
            }

            return new Point((int)x, (int)y);
        }

        private static double EmaSmoothing(double previousValue, double currentValue, double smoothingFactor) => currentValue * smoothingFactor + previousValue * (1 - smoothingFactor);

        public static async Task DoTriggerClick()
        {
            int timeSinceLastClick = (int)(DateTime.UtcNow - LastClickTime).TotalMilliseconds;
            int triggerDelayMilliseconds = (int)(Dictionary.sliderSettings["Auto Trigger Delay"] * 1000);
            const int clickDelayMilliseconds = 20;

            if (timeSinceLastClick < triggerDelayMilliseconds && LastClickTime != DateTime.MinValue)
            {
                return;
            }

            string mouseMovementMethod = Dictionary.dropdownState["Mouse Movement Method"];
            Action mouseDownAction, mouseUpAction;

            (mouseDownAction, mouseUpAction) = GetMouseActions(mouseMovementMethod);

            mouseDownAction.Invoke();
            await Task.Delay(clickDelayMilliseconds);
            mouseUpAction.Invoke();

            LastClickTime = DateTime.UtcNow;

            static (Action, Action) GetMouseActions(string method)
            {
                return method switch
                {
                    "SendInput" => (
                        () => SendInputMouse.SendMouseCommand(MOUSEEVENTF_LEFTDOWN),
                        () => SendInputMouse.SendMouseCommand(MOUSEEVENTF_LEFTUP)
                    ),
                    "LG HUB" => (
                        () => LGMouse.Move(1, 0, 0, 0),
                        () => LGMouse.Move(0, 0, 0, 0)
                    ),
                    "Razer Synapse (Require Razer Peripheral)" => (
                        () => RZMouse.mouse_click(1),
                        () => RZMouse.mouse_click(0)
                    ),
                    "RP2040 HID" => (
                        () => RP2040Mouse.Press(RP2040Mouse.Left),
                        () => RP2040Mouse.Release(RP2040Mouse.Left)
                    ),
                    _ => (
                        () => mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0),
                        () => mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0)
                    )
                };
            }
        }

        public static void DoAntiRecoil()
        {
            int timeSinceLastClick = Math.Abs(DateTime.UtcNow.Millisecond - LastAntiRecoilClickTime);

            if (timeSinceLastClick < Dictionary.AntiRecoilSettings["Fire Rate"])
            {
                return;
            }

            int xRecoil = (int)Dictionary.AntiRecoilSettings["X Recoil (Left/Right)"];
            int yRecoil = (int)Dictionary.AntiRecoilSettings["Y Recoil (Up/Down)"];

            switch (Dictionary.dropdownState["Mouse Movement Method"])
            {
                case "SendInput":
                    SendInputMouse.SendMouseCommand(MOUSEEVENTF_MOVE, xRecoil, yRecoil);
                    break;

                case "LG HUB":
                    LGMouse.Move(0, xRecoil, yRecoil, 0);
                    break;

                case "Razer Synapse (Require Razer Peripheral)":
                    RZMouse.mouse_move(xRecoil, yRecoil, true);
                    break;

                case "RP2040 HID":
                    _ = RP2040Mouse.Move(xRecoil, yRecoil);
                    break;

                default:
                    mouse_event(MOUSEEVENTF_MOVE, (uint)xRecoil, (uint)yRecoil, 0, 0);
                    break;
            }

            LastAntiRecoilClickTime = DateTime.UtcNow.Millisecond;
        }

        public static void MoveCrosshair(int detectedX, int detectedY)
        {
            int halfScreenWidth = (int)ScreenWidth / 2;
            int halfScreenHeight = (int)ScreenHeight / 2;

            int targetX = detectedX - halfScreenWidth;
            int targetY = detectedY - halfScreenHeight;

            double aspectRatioCorrection = ScreenWidth / ScreenHeight;

            int MouseJitter = (int)Dictionary.sliderSettings["Mouse Jitter"];
            int jitterX = MouseRandom.Next(-MouseJitter, MouseJitter);
            int jitterY = MouseRandom.Next(-MouseJitter, MouseJitter);

            Point start = new(0, 0);
            Point end = new(targetX, targetY);
            Point control1 = new(start.X + (end.X - start.X) / 3, start.Y + (end.Y - start.Y) / 3);
            Point control2 = new(start.X + 2 * (end.X - start.X) / 3, start.Y + 2 * (end.Y - start.Y) / 3);
            Point newPosition = CubicBezier(start, end, control1, control2, 1 - Dictionary.sliderSettings["Mouse Sensitivity (+/-)"]);

            // #region agent log
            var _dbgEma = IsEMASmoothingEnabled ? "true" : "false";
            DebugLog7c0051.L("CDE", "MouseManager.cs:162", "bezier", "{\"detX\":" + detectedX + ",\"detY\":" + detectedY + ",\"tX\":" + targetX + ",\"tY\":" + targetY + ",\"npX\":" + newPosition.X + ",\"npY\":" + newPosition.Y + ",\"sens\":" + DebugLog7c0051.N(Dictionary.sliderSettings["Mouse Sensitivity (+/-)"]) + ",\"ema\":" + _dbgEma + ",\"prevX\":" + DebugLog7c0051.N(previousX) + ",\"prevY\":" + DebugLog7c0051.N(previousY) + "}");
            // #endregion

            targetX = Math.Clamp(targetX, -150, 150);
            targetY = Math.Clamp(targetY, -150, 150);

            targetY = (int)(targetY * aspectRatioCorrection);

            targetX += jitterX;
            targetY += jitterY;

            switch (Dictionary.dropdownState["Mouse Movement Method"])
            {
                case "SendInput":
                    SendInputMouse.SendMouseCommand(MOUSEEVENTF_MOVE, newPosition.X, newPosition.Y);
                    break;

                case "LG HUB":
                    LGMouse.Move(0, newPosition.X, newPosition.Y, 0);
                    break;

                case "Razer Synapse (Require Razer Peripheral)":
                    RZMouse.mouse_move(newPosition.X, newPosition.Y, true);
                    break;

                case "RP2040 HID":
                    // #region agent log
                    var _dbgSw = System.Diagnostics.Stopwatch.StartNew();
                    // #endregion
                    _ = RP2040Mouse.Move(newPosition.X, newPosition.Y);
                    // #region agent log
                    _dbgSw.Stop(); DebugLog7c0051.L("A", "MouseManager.cs:187", "rp2040_move", "{\"x\":" + newPosition.X + ",\"y\":" + newPosition.Y + ",\"ms\":" + DebugLog7c0051.N(_dbgSw.Elapsed.TotalMilliseconds) + "}");
                    // #endregion
                    break;

                default:
                    mouse_event(MOUSEEVENTF_MOVE, (uint)newPosition.X, (uint)newPosition.Y, 0, 0);
                    break;
            }

            if (Dictionary.toggleState["Auto Trigger"])
            {
                Task.Run(DoTriggerClick);
            }
        }
    }
}