// AutoGym · Windows x64 · 中文界面 3840×2160
// 使用 .NET Framework 4.x 的 64 位 csc.exe 编译
// csc.exe /optimize+ /platform:x64 /codepage:65001 /r:System.Drawing.dll /target:winexe /r:System.Windows.Forms.dll /out:AutoGym.exe AutoGym.cs
// 托盘版。前台游戏按 F8 检查入口并开始一轮，F12 中断。
using System;

using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;


internal static class Gym
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Rectangle r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point p);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int p);
    [DllImport("winmm.dll")] static extern int timeEndPeriod(int p);
    const int C = 360, N = 2 * C;
    static IntPtr game;
    static Point origin;
    static Bitmap bmp = new Bitmap(N, N, PixelFormat.Format32bppRgb);
    static Graphics g = Graphics.FromImage(bmp);
    static int[] pix = new int[N * N];
    static int Green(int x, int y) { return (pix[(y + C) * N + x + C] >> 8) & 255; }
    static bool IsGame(IntPtr h)
    {
        uint pid;
        if (h == IntPtr.Zero || GetWindowThreadProcessId(h, out pid) == 0) return false;
        try { using (var proc = Process.GetProcessById((int)pid)) return proc.ProcessName.Equals("EscapeFromTarkov", StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; }
    }
    static bool InFront()
    {
        return !closing && !cancel && GetForegroundWindow() == game && GetAsyncKeyState(0x7b) >= 0 && GetAsyncKeyState(27) >= 0;
    }
    static bool Locate()
    {
        Rectangle r; Point p = Point.Empty;
        if (!GetClientRect(game, out r) || !ClientToScreen(game, ref p)) return false;
        if (r.Width != 3840 || r.Height != 2160) throw new Exception(r.Width + "x" + r.Height + " 请使用 3840×2160 游戏分辨率。");
        origin = new Point(p.X + r.Width / 2 - C, p.Y + r.Height / 2 - C);
        return true;
    }
    static void ReadBitmap()
    {
        BitmapData data = bmp.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try { Marshal.Copy(data.Scan0, pix, 0, pix.Length); }
        finally { bmp.UnlockBits(data); }
    }
    static bool Grab(bool gym = false)
    {
        if (!InFront() || !Locate()) return false;
        if (gym) origin.Y += 540;
        g.CopyFromScreen(origin, Point.Empty, bmp.Size, CopyPixelOperation.SourceCopy);
        ReadBitmap();
        return InFront();
    }

    // 在入口提示上采样 45×20 个笔画特征，另检查手形图标。
    const string signature = "000420880880003104e8441ff11025c224220881aa17e110450f50c00887a48e868044162476250220bfbeb1781141e4902947fe4c04c14204428227c2942215f3ea17e110a88910840887444c84b0441a22c8558220f11642ea210588d31651082fc4a89290422227617102011010498";
    static bool Ready()
    {
        int hand = 0;
        for (int y = -15; y < 16; y++) for (int x = -15; x < 16; x++) if (Green(x, y) > 165) hand++;
        if (hand < 250 || hand > 825) return false;
        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
            {
                int bg = Green(-51 + dx, -65 + dy);
                if (bg < 95 || bg > 230 || Green(-57 + dx, -65 + dy) > 70 || Green(50 + dx, -65 + dy) < 90) continue;
                int errors = 0, i = 0;
                for (int y = -72; y <= -53 && errors <= 100; y++) for (int x = -46; x <= 43; x += 2, i++)
                    {
                        int mask = 8 >> (i % 4);
                        bool ink = ("0123456789abcdef".IndexOf(signature[i / 4]) & mask) != 0;
                        if ((Green(x + dx, y + dy) < bg * .62) != ink) errors++;
                    }
                if (errors <= 100) return true;
            }
        return false;
    }
    const int R = 309, K = 72;
    static int[] map = new int[R * K];
    static int[] curve = new int[R];
    // 以六边形内切圆半径为索引，每条边取 12 个样本。
    static void Build()
    {
        for (int r = 1; r < R; r++) for (int j = 0; j < K; j++)
            {
                double a = (j / 12) * Math.PI / 3;
                double t = ((j % 12) - 5.5) / 10.5;
                int x = (int)Math.Floor(r * (Math.Cos(a) - t * Math.Sin(a)));
                int y = (int)Math.Floor(r * (Math.Sin(a) + t * Math.Cos(a)));
                map[r * K + j] = (C + y) * N + C + x;
            }
    }
    static void Profile()
    {
        var m = map; var l = curve;
        for (int r = 1; r < R; r++)
        {
            int sum = 0;
            for (int j = r * K; j < (r + 1) * K; j++) sum += (pix[m[j]] >> 8) & 255;
            l[r] = sum / K;
        }
    }
    static int Sharp()
    {
        int[] l = curve; int best = 0;
        for (int i = 36; i < R - 3; i++) best = Math.Max(best, Math.Abs(l[i + 3] - l[i]));
        return best;
    }
    static int inner, outer, ring;

    static void Measure()
    {
        Profile();
        int score = Sharp();
        inner = outer = ring = 0;
        if (score < 46) return;
        int[] l = curve;
        for (int r = 78; r < R - 1; r++)
        {
            if (l[r] < 158) continue;
            int start = r, peak = 0;
            while (r < R - 1 && l[r] >= 158) { peak = Math.Max(peak, l[r]); r++; }
            if (outer == 0 && start >= 82 && start <= 225 && (r - start >= 5 || (start >= 100 && start <= 106 && r - start >= 3)) && r - start <= 46 && peak >= 180)
            {
                inner = start; outer = r - 1;
            }
            else if (outer > 0 && r - start <= 9 && peak >= 166)
            {
                ring = (start + r - 1) / 2; break;
            }
        }
    }
    // 所有位置和计时器只属于一次训练，托盘继续运行时不能沿用上轮的冷却或速度。
    static double lastSeen, lastClick, prevTime, firstTime, speed, due;
    static int oldRing, high, low, top, steps;
    static double frameMs, lastMotion, totalMotion;
    static int transitions;
    static readonly double[] arrivals = new double[12], ordered = new double[12];
    static int samples;
    // 用本轮最近的几次真实落点，估计预测时刻与游戏判定时刻之间的偏差。
    static readonly double[] delays = new double[5];
    static int delayCount;
    static double targetTime, compensation;
    static double CalibratedDelay()
    {
        int count = Math.Min(delays.Length, delayCount);
        if (count < 3) return 15;
        Array.Copy(delays, ordered, count);
        Array.Sort(ordered, 0, count);
        double median = (ordered[(count - 1) / 2] + ordered[count / 2]) / 2;
        // 单次波动不能主导校准，过于分散时退回基础值。
        int stable = 0;
        for (int i = 0; i < count; i++) if (Math.Abs(ordered[i] - median) <= 5) stable++;
        if (stable < 3) return 15;
        return 15 + Math.Max(-4, Math.Min(4, (median - 15) * .70));
    }
    static double FeedbackPosition(int color)
    {
        // 反馈环里的细线比周围亮。红色和绿色反馈的亮度不同。
        int a = low - 9, b = top + 9, peak = a;
        for (int i = a + 1; i <= b; i++) if (curve[i] > curve[peak]) peak = i;
        if (peak <= a + 2 || peak >= b - 2 || curve[peak] < (color > 0 ? 108 : 65)) return double.NaN;
        if (curve[peak] - Math.Max(curve[peak - 3], curve[peak + 3]) < 9) return double.NaN;
        double sum = 0, total = 0;
        for (int i = peak - 2; i <= peak + 2; i++)
        {
            int weight = Math.Max(0, curve[i] - curve[peak] + 14);
            sum += i * weight; total += weight;
        }
        return sum / total;
    }
    static void LearnDelay(double sent, double position)
    {
        if (double.IsNaN(position) || frameMs > 8.7 || speed < .26 || top - low > 18) return;
        double measured = targetTime - sent + ((low + top) * .5 - position) / speed;
        if (measured >= 4 && measured <= 29) delays[delayCount++ % delays.Length] = measured;
    }
    static void ClearTrack()
    {
        oldRing = high = steps = samples = 0;
        firstTime = prevTime = lastMotion = speed = 0;
    }
    static void ResetRound()
    {
        ClearTrack();
        delayCount = 0;
        lastSeen = -1; lastClick = -2000;
        frameMs = 1000.0 / 144;
        totalMotion = due = transitions = high = low = top = 0;
        inner = outer = ring = 0;
    }

    static void ObserveMotion(double ms)
    {
        double dt = ms - lastMotion;
        if (steps >= 2 && dt >= 3 && dt <= 36)
        {
            totalMotion += dt; transitions++;
            if (transitions >= 12) frameMs = totalMotion / transitions;
        }
        lastMotion = ms;
    }

    // 每个独立画面都能估算细框到达判定区中线的时刻。重复画面不重复投票。
    // 两框重叠后检测到的外边界不稳定，继续使用相交前的固定边界与时间样本。
    static bool Decide(double ms)
    {
        Measure();
        if (ms - lastClick < 700 || outer == 0) return false;
        if (ms - prevTime > 150 || Math.Abs(inner - low) > 5 || ring > oldRing + 9)
            ClearTrack();
        if (ring > outer)
        {
            if (oldRing == 0)
            {
                high = oldRing = ring; firstTime = prevTime = lastMotion = ms;
                low = inner; top = outer;
                return false;
            }
            if (ring < oldRing && ring > oldRing - 28)
            {
                steps++;
                ObserveMotion(ms);
                oldRing = ring; prevTime = ms;
                if (steps >= 3) lastSeen = ms;
                if (ms - firstTime >= 45)
                {
                    speed = (high - ring) / (ms - firstTime);
                    if (speed >= .065 && speed <= .85 && steps >= 4 && ring - top <= 75)
                    {
                        double toMiddle = (ring + .25 - top) / speed + Math.Min((top - low) * .5 / speed, 68);
                        arrivals[samples++ % arrivals.Length] = ms + toMiddle;
                    }
                }
            }
        }
        if (steps < 4 || high - top < 22 || ms - prevTime > 130 || samples < 3 || speed < .065 || speed > .85)
            return false;
        int n = Math.Min(samples, arrivals.Length);
        Array.Copy(arrivals, ordered, n);
        Array.Sort(ordered, 0, n);
        double crossing = (ordered[n / 2] + ordered[(n - 1) / 2]) / 2;
        // 快速采样时沿用本机实测的显示及输入延时，其他速率按画面更新间隔估计。
        double latency = frameMs <= 8.7 ? 15.0 : Math.Min(42, 2 * frameMs + 3.5);
        if (top - low <= 4 && speed >= .40 && frameMs <= 8.7) latency = CalibratedDelay();
        due = crossing - latency;
        double remaining = due - ms;
        // 在细框即将重叠之前锁定本次点击，避免等待下一张截图跨过窄判定区。
        double horizon = top - low >= 7 ? 32 : Math.Min(25, Math.Max(17, frameMs * 3.2));
        if (remaining > horizon || remaining < -Math.Max(frameMs + 3, (top - low) * .5 / speed)) return false;
        if (oldRing - top > speed * (horizon + latency + 12) + 5) return false;
        targetTime = crossing;
        compensation = latency;
        lastClick = Math.Max(ms, due);
        return true;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint keyFlags;
        [FieldOffset(20)] public uint mouseFlags;
    }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, ref Input input, int size);
    static void Send(bool key, bool up)
    {
        Input i = key ? new Input { type = 1, scan = 0x21, keyFlags = up ? 10u : 8u } : new Input { mouseFlags = up ? 4u : 2u };
        if (SendInput(1, ref i, 40) != 1) throw new Exception("Windows 输入失败。");
    }
    static void Tap(bool key)
    {
        if (!InFront() || GetAsyncKeyState(1) < 0 || GetAsyncKeyState(0x46) < 0) throw new Exception("失去焦点、用户中断或按键被占用。");
        Send(key, false);
        try { Thread.Sleep(key ? 68 : 29); } finally { Send(key, true); }
    }
    // 仅用于统计，颜色不参与点击判定。沿判定框的六条边取样。
    static int Feedback()
    {
        int green = 0, red = 0;
        int start = K * ((low + top) / 2);
        for (int j = start; j < start + K; j++)
        {
            int p = pix[map[j]];
            int d = ((p >> 8) & 255) - ((p >> 16) & 255);
            if (d > 15) green++;
            if (d < -20) red++;
        }
        return green > K * .62 ? 1 : (red > K * .62 ? -1 : 0);
    }
    const int StartKey = 0x77; // F8
    static volatile bool closing, cancel;
    static volatile string status = "待命";
    static volatile string result = "尚未训练";
    static readonly object sync = new object();
    static readonly StringBuilder history = new StringBuilder();
    static int round;
    static string testLog;
    static bool Down(int key) { return GetAsyncKeyState(key) < 0; }
    static void Note(string msg)
    {
        lock (sync)
        {
            if (history.Length > 32000) history.Remove(0, history.ToString().IndexOf('\n', 6000) + 1);
            history.AppendLine(msg);
        }
    }
    static void Finish(string msg)
    {
        Note(msg);
        result = msg;
        if (testLog != null)
        {
            try { lock (sync) System.IO.File.WriteAllText(testLog, history.ToString(), Encoding.UTF8); }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
    // 只接受按下沿。每次尝试后必须先松开，训练中的重复按键不会排队。
    sealed class Trigger
    {
        bool armed;
        public bool Poll(bool down)
        {
            if (!down) { armed = true; return false; }
            if (!armed) return false;
            armed = false;
            return true;
        }
    }
    static void Listen()
    {
        var key = new Trigger();
        while (!closing)
        {
            if (key.Poll(Down(StartKey)) && !Down(16) && !Down(17) && !Down(18))
            {
                game = GetForegroundWindow();
                if (IsGame(game) && InFront())
                {
                    status = "核对入口";
                    Note("\r\n" + DateTime.Now.ToString("HH:mm:ss") + "    F8");
                    try
                    {
                        if (!ConfirmPrompt()) Finish("未确认「开始锻炼」，请对准后再按 F8");
                        else if (!closing && !cancel)
                        {
                            timeBeginPeriod(1);
                            try { Train(); } finally { timeEndPeriod(1); }
                        }
                    }
                    catch (Exception e) { Finish("已停止  " + e.Message); }
                    finally { cancel = false; status = "待命"; }
                }
            }
            Thread.Sleep(12);
        }
    }
    static bool ConfirmPrompt()
    {
        // 按键当时必须已看到入口，失败不延迟触发。
        for (int i = 0; i < 4; i++)
        {
            if (i > 0) Thread.Sleep(33);
            if (!Grab() || !Ready()) return false;
        }
        return InFront() && IsGame(game);
    }
    static bool WaitForClick(Stopwatch sw)
    {
        // 每隔约 1 ms 检查一次焦点和停止信号，点击前 Tap 再核对一次。
        while (true)
        {
            if (!InFront()) return false;
            double left = due - sw.Elapsed.TotalMilliseconds;
            if (left <= 0) return true;
            if (left > 3) Thread.Sleep(1);
            else Thread.SpinWait(45);
        }
    }
    static void Train()
    {
        ResetRound();
        var sw = Stopwatch.StartNew();
        Tap(true);
        status = "训练中";
        Note("第 " + (++round) + " 轮    已按 F");
        int count = 0, frames = 0, green = 0, red = 0, yes = 0, no = 0;
        double sentAt = 0, previousPoint = double.NaN, position = double.NaN;
        int previousColor = 0;
        bool pending = false;
        string reason = "已到运行时限";
        while (sw.ElapsedMilliseconds < 55000)
        {
            if (!Grab(true)) { reason = "用户中断或切出游戏"; break; }
            double ms = sw.Elapsed.TotalMilliseconds;
            frames++;
            if (pending && ms - sentAt >= 42)
            {
                int color = Feedback();
                if (color != 0 && speed >= .26)
                {
                    Profile();
                    double p = FeedbackPosition(color);
                    if (previousColor == color && Math.Abs(previousPoint - p) <= 1.25)
                        position = (previousPoint + p) * .5;
                    previousPoint = p; previousColor = color;
                }
                if (color > 0) yes++;
                if (color < 0) no++;
                if (yes >= 2 || no >= 2 || ms - sentAt > 165)
                {
                    pending = false;
                    if (yes > no) green++;
                    else if (no > yes) red++;
                    Note(String.Format("  {0,2}     {1,5:F2} 秒     {2}–{3} px     {4:0} px/s     {5} 帧     {6}",
                           count, sentAt / 1000, low, top, speed * 1000, Math.Min(samples, arrivals.Length), yes > no ? "绿色" : no > yes ? "红色" : "未确认"));
                    if (yes != no) LearnDelay(sentAt, position);
                    if (top - low <= 4 || no > yes)
                    {
                        string point = double.IsNaN(position) ? "无法确定" : position.ToString("F1") + " px";
                        Note(String.Format("        估计落点 {0}    补偿 {1:F1} ms    调度偏差 {2:+0.0;-0.0;0.0} ms", point, compensation, sentAt - due));
                    }
                    if (count >= 15) { reason = "已完成 15 次点击"; break; }
                }
            }
            if (!pending && Decide(ms))
            {
                if (!WaitForClick(sw)) { reason = "用户中断或切出游戏"; break; }
                sentAt = sw.Elapsed.TotalMilliseconds;
                Tap(false);
                previousPoint = position = double.NaN; previousColor = 0;
                pending = true; yes = no = 0; count++;
                status = "训练中  " + count + " / 15";
            }
            if (lastSeen < 0 && ms > 12000) { reason = "未识别到训练框"; break; }
            if (lastSeen >= 0 && ms - lastSeen > 4200) { reason = "训练框已消失"; break; }
            Thread.Sleep(1);
        }
        Note(String.Format("{0}    平均采样 {1:0} 帧/秒", reason, frames * 1000.0 / sw.Elapsed.TotalMilliseconds));
        Finish(String.Format("第 {0} 轮    点击 {1}    绿 {2}    红 {3}    未确认 {4}", round, count, green, red, count - green - red));
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static Icon TrayIcon()
    {
        using (var bitmap = new Bitmap(32, 32))
        using (var canvas = Graphics.FromImage(bitmap))
        using (var pen = new Pen(Color.FromArgb(90, 234, 190), 3.5f))
        {
            canvas.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var points = new Point[] { new Point(16, 2), new Point(28, 9), new Point(28, 23), new Point(16, 30), new Point(4, 23), new Point(4, 9) };
            canvas.FillPolygon(Brushes.Black, points);
            canvas.DrawPolygon(pen, points);
            canvas.FillEllipse(Brushes.White, 12, 12, 8, 8);
            IntPtr handle = bitmap.GetHicon();
            try { using (var ico = Icon.FromHandle(handle)) return (Icon)ico.Clone(); }
            finally { DestroyIcon(handle); }
        }
    }

    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr handle);

    // 所有布局都以 96 DPI 为基准。窗口、内边距和文字在同一次布局中缩放。
    sealed class RecordWindow : Form
    {
        readonly TextBox log = new TextBox();
        readonly Color mint = Color.FromArgb(108, 232, 196);
        readonly Color muted = Color.FromArgb(171, 185, 197);
        readonly Color panel = Color.FromArgb(31, 39, 47);
        float scale = 1;
        string shownStatus = "", shownResult = "";
        Font logFont;
        int Px(int n) { return (int)Math.Round(n * scale); }
        public RecordWindow()
        {
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Text = "AutoGym   ·   训练记录";
            BackColor = Color.FromArgb(20, 27, 33);
            ForeColor = Color.FromArgb(239, 246, 248);
            DoubleBuffered = true;
            ResizeRedraw = true;
            log.Multiline = true; log.ReadOnly = true; log.TabStop = false;
            log.BorderStyle = BorderStyle.None; log.ScrollBars = ScrollBars.Vertical;
            log.BackColor = panel; log.ForeColor = ForeColor; log.Visible = false;
            Controls.Add(log);
            FormClosing += (s, e) => { if (!closing && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try { scale = GetDpiForWindow(Handle) / 96f; }
            catch (EntryPointNotFoundException) { using (var dc = CreateGraphics()) scale = dc.DpiX / 96f; }
            if (scale < .75f) scale = 1;
            UpdateScale();
            var area = Screen.FromHandle(Handle).WorkingArea;
            ClientSize = new Size(Math.Min(Px(648), area.Width - Px(50)), Math.Min(Px(412), area.Height - Px(75)));
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            UpdateContent();
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0 && log != null)
            {
                var rect = (Rectangle)Marshal.PtrToStructure(m.LParam, typeof(Rectangle));
                scale = (m.WParam.ToInt32() & 65535) / 96f;
                UpdateScale();
                Bounds = Rectangle.FromLTRB(rect.X, rect.Y, rect.Width, rect.Height);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }
        void UpdateScale()
        {
            var previous = logFont;
            logFont = new Font("Microsoft YaHei UI", Px(15), FontStyle.Regular, GraphicsUnit.Pixel);
            log.Font = logFont;
            if (previous != null) previous.Dispose();
            MinimumSize = new Size(Px(532), Px(335));
            Arrange();
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && logFont != null) { logFont.Dispose(); logFont = null; }
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (log != null) Arrange(); }
        void Arrange()
        {
            log.SetBounds(Px(24), Px(100), Math.Max(1, ClientSize.Width - Px(38)), Math.Max(1, ClientSize.Height - Px(178)));
            Invalidate();
        }
        public void UpdateContent()
        {
            if (shownStatus != status || shownResult != result) { shownStatus = status; shownResult = result; Invalidate(); }
            string value;
            lock (sync) value = history.ToString().TrimStart('\r', '\n');
            if (log.Text != value) { log.Text = value; log.Visible = value.Length != 0; log.SelectionStart = value.Length; log.ScrollToCaret(); Invalidate(); }
        }
        void Draw(Graphics dc, string text, int x, int y, int w, int h, int size, Color color, bool bold = false, StringAlignment align = StringAlignment.Near)
        {
            using (var font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = align, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                dc.DrawString(text, font, brush, new RectangleF(x, y, w, h), fmt);
        }
        void Key(Graphics dc, string text, int x, int y, int w)
        {
            using (var brush = new SolidBrush(Color.FromArgb(48, 65, 72))) dc.FillRectangle(brush, x, y, w, 27);
            Draw(dc, text, x, y, w, 27, 14, mint, true, StringAlignment.Center);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var dc = e.Graphics;
            dc.ScaleTransform(scale, scale);
            dc.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            dc.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = (int)(ClientSize.Width / scale), h = (int)(ClientSize.Height / scale);
            using (var brush = new SolidBrush(panel)) dc.FillRectangle(brush, 0, 84, w + 1, Math.Max(1, h - 144));
            Draw(dc, "训练记录", 22, 10, 200, 37, 21, ForeColor, true);
            Draw(dc, shownResult, 23, 43, w - 46, 29, 14, muted);
            string state = shownStatus;
            int right = state.Length > 4 ? 145 : 66;
            using (var brush = new SolidBrush(mint)) dc.FillEllipse(brush, w - right, 25, 9, 9);
            Draw(dc, state, w - right + 14, 14, right - 16, 30, 14, mint, true);
            if (log.TextLength == 0)
            {
                int cx = w / 2, cy = (h + 24) / 2;
                using (var pen = new Pen(mint, 2.5f))
                {
                    dc.DrawPolygon(pen, new Point[] { new Point(cx, cy - 61), new Point(cx + 21, cy - 49), new Point(cx + 21, cy - 25), new Point(cx, cy - 13), new Point(cx - 21, cy - 25), new Point(cx - 21, cy - 49) });
                    using (var brush = new SolidBrush(mint)) dc.FillEllipse(brush, cx - 4, cy - 41, 8, 8);
                }
                Draw(dc, "等待开始", 0, cy, w, 34, 19, ForeColor, true, StringAlignment.Center);
                Draw(dc, "在游戏中对准「开始锻炼」，按 F8 开始一轮", 0, cy + 36, w, 27, 15, muted, false, StringAlignment.Center);
            }
            Key(dc, "F8", 22, h - 44, 38); Draw(dc, "开始一轮", 67, h - 47, 82, 32, 14, ForeColor);
            Key(dc, "F12", 160, h - 44, 45); Draw(dc, "停止本轮", 213, h - 47, 82, 32, 14, ForeColor);
            Draw(dc, "关闭窗口后仍在托盘运行", 288, h - 47, w - 308, 32, 13, muted, false, StringAlignment.Far);
        }
    }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);

    // 托盘菜单是独立的弹窗。每次打开时按鼠标所在显示器的有效 DPI 布局。
    sealed class TrayMenu : ContextMenuStrip
    {
        sealed class Row : ToolStripMenuItem
        {
            public string Detail;
            public int Height96;
            public float ScaleFactor;
            public bool IsHeading;
            public Row(string title, int height, EventHandler click) : base(title, null, click)
            {
                Height96 = height;
                AutoSize = false;
                Margin = Padding.Empty;
                Padding = Padding.Empty;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var dc = e.Graphics;
                var saved = dc.Save();
                try
                {
                    float scale = ScaleFactor > 0 ? ScaleFactor : 1;
                    dc.ScaleTransform(scale, scale);
                    dc.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    dc.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    int w = (int)Math.Round(Width / scale);
                    if (Selected && Enabled)
                        using (var hover = new SolidBrush(Color.FromArgb(48, 65, 72)))
                            dc.FillRectangle(hover, 4, 1, w - 8, Height96 - 2);
                    Color accent = Color.FromArgb(108, 232, 196);
                    Color muted = Color.FromArgb(177, 190, 199);
                    if (IsHeading)
                    {
                        using (var dot = new SolidBrush(accent)) dc.FillEllipse(dot, 16, 14, 8, 8);
                        Write(dc, Text, 30, 4, w - 42, 27, 14, accent, true, false);
                        Write(dc, Detail, 14, 30, w - 26, 24, 13, muted, false, false);
                    }
                    else
                    {
                        Write(dc, Text, 14, 0, w - 28, Height96, 14, Enabled ? Color.WhiteSmoke : Color.FromArgb(134, 149, 160), false, false);
                        if (Detail != null) Write(dc, Detail, 14, 0, w - 28, Height96, 13, Enabled ? accent : Color.FromArgb(134, 149, 160), false, true);
                    }
                }
                finally { dc.Restore(saved); }
            }
            static void Write(Graphics dc, string text, int x, int y, int width, int height, int size, Color color, bool bold, bool right)
            {
                using (var brush = new SolidBrush(color))
                using (var font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                using (var format = new StringFormat { Alignment = right ? StringAlignment.Far : StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    dc.DrawString(text ?? "", font, brush, new RectangleF(x, y, width, height), format);
            }
        }
        sealed class MenuRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(e.ToolStrip.BackColor); }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var border = new Pen(Color.FromArgb(66, 80, 89))) e.Graphics.DrawRectangle(border, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                int inset = e.Item.Width / 20;
                using (var pen = new Pen(Color.FromArgb(62, 76, 87))) e.Graphics.DrawLine(pen, inset, e.Item.Height / 2, e.Item.Width - inset, e.Item.Height / 2);
            }
        }
        readonly Row heading, stop;
        public TrayMenu(Action display)
        {
            ShowImageMargin = false; ShowCheckMargin = false;
            AutoSize = false;
            LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow;
            CanOverflow = false;
            BackColor = Color.FromArgb(25, 33, 41);
            Renderer = new MenuRenderer();
            heading = new Row("待命", 60, null) { Enabled = false, IsHeading = true };
            stop = new Row("停止本轮", 36, (s, e) => { if (status != "待命") cancel = true; }) { Detail = "F12" };
            Items.Add(heading);
            Items.Add(new ToolStripSeparator { AutoSize = false, Margin = Padding.Empty });
            Items.Add(new Row("查看训练记录", 36, (s, e) => display()));
            Items.Add(stop);
            Items.Add(new ToolStripSeparator { AutoSize = false, Margin = Padding.Empty });
            Items.Add(new Row("退出 AutoGym", 36, (s, e) => { closing = true; Application.ExitThread(); }));
            RefreshStatus();
            ApplyDpi(PointerDpi());
        }
        static int PointerDpi()
        {
            uint dx, dy;
            try
            {
                if (GetDpiForMonitor(MonitorFromPoint(Cursor.Position, 2), 0, out dx, out dy) == 0 && dx >= 96 && dx <= 768) return (int)dx;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            using (var dc = Graphics.FromHwnd(IntPtr.Zero)) return (int)dc.DpiX;
        }
        public void RefreshStatus()
        {
            string current = status;
            heading.Text = current;
            heading.Detail = result.Replace("    ", "  ");
            stop.Enabled = current != "待命";
            if (Visible) Invalidate();
        }
        public void ApplyDpi(int dpi)
        {
            float s = dpi / 96f;
            int width = (int)Math.Round(310 * s);
            int edge = 2;
            int height = 2 * edge;
            SuspendLayout();
            try
            {
                Padding = new Padding(edge);
                foreach (ToolStripItem item in Items)
                {
                    var row = item as Row;
                    if (row != null) row.ScaleFactor = s;
                    int h = (int)Math.Round((row == null ? 7 : row.Height96) * s);
                    item.Size = new Size(width, h);
                    height += h;
                }
                Size = new Size(width, height);
            }
            finally { ResumeLayout(true); }
        }
        public void Prepare() { RefreshStatus(); ApplyDpi(PointerDpi()); }
        protected override void OnOpening(System.ComponentModel.CancelEventArgs e)
        {
            Prepare();
            base.OnOpening(e);
        }
    }

    [STAThread]
    static void Main()
    {
        try { if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware(); } catch (EntryPointNotFoundException) { SetProcessDPIAware(); }
        Application.EnableVisualStyles();
        bool first;
        using (var instance = new Mutex(true, @"Local\GymScreenOnce4K", out first))
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\AutoGymTrayView", out firstView))
        {
            if (!first)
            {
                if (!firstView) show.Set();
                else MessageBox.Show("旧版仍在运行。请关闭旧版窗口，再启动托盘版。", "AutoGym");
                return;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--diagnose") >= 0)
                testLog = System.IO.Path.Combine(Environment.CurrentDirectory, "AutoGym-test.log");
            Build();
            Action displayMenu = null;
            using (var icon = TrayIcon())
            using (var tray = new NotifyIcon())
            using (var menu = new TrayMenu(() => displayMenu()))
            using (var view = new RecordWindow())
            using (var timer = new System.Windows.Forms.Timer())
            {
                view.Icon = icon;
                Action redraw = view.UpdateContent;
                Action display = () => { redraw(); view.Show(); view.WindowState = FormWindowState.Normal; view.Activate(); };
                displayMenu = display;
                tray.MouseDown += (s, e) => { if (e.Button == MouseButtons.Right) menu.Prepare(); };
                tray.Icon = icon; tray.ContextMenuStrip = menu; tray.Text = "AutoGym · F8 开始一轮 · F12 停止";
                tray.DoubleClick += (s, e) => display(); tray.Visible = true;
                tray.ShowBalloonTip(2500, "AutoGym 已待命", "在游戏中按 F8 开始一轮，F12 停止。双击托盘图标查看记录。", ToolTipIcon.Info);
                var worker = new Thread(Listen) { IsBackground = true };
                worker.Start();
                timer.Interval = 300;
                timer.Tick += (s, e) =>
                {
                    string current = status;
                    if (menu.Visible) menu.RefreshStatus();

                    string tip = "AutoGym   " + current + "\n" + (current == "待命" ? "F8 开始一轮  ·  " : "F12 停止  ·  ") + result;
                    if (tip.Length > 63) tip = tip.Substring(0, 63);
                    if (tray.Text != tip) tray.Text = tip;
                    if (show.WaitOne(0)) display();
                    else if (view.Visible) redraw();
                };
                timer.Start();
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--show") >= 0) display();
                try { Application.Run(); }
                finally { closing = true; timer.Stop(); tray.Visible = false; worker.Join(); g.Dispose(); bmp.Dispose(); }
            }
        }
    }
    static bool firstView;
}







