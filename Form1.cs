using System.Media;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MockPrinter
{
    public partial class Form1 : Form
    {
        // ---- Geometry shared with Assets/printer.png (drawn at 1110x799) ----
        // The receipt paper is bottom-anchored inside the printer's slot and
        // grows upward, so it appears to rise out of the paper tray.
        private const int PaperBottom = 345;
        private const int PaperMinHeight = 50;
        private const int PaperMaxHeight = 500;
        private const int SlideStep = 33;

        private const float BaseFontSize = 10f;
        private const string ReceiptFontFamily = "Consolas";
        private const string CutMarker = "\n~~~~~~~~~~~~~~~~~~~~~~~~~CUT~~~~~~~~~~~~~~~~~~~~~~~~~\n";
        private const int DefaultPort = 9100;

        // Near-black instead of pure black: the window uses TransparencyKey=Black,
        // so any pure-black pixel (including text) would punch a hole in the window.
        private static readonly Color InkColor = Color.FromArgb(24, 24, 24);

        private static readonly string AssetsDirectory = Path.Combine(AppContext.BaseDirectory, "Assets");
        private static readonly Encoding ReceiptEncoding = CreateReceiptEncoding();

        private readonly string _receiptsDirectory = ResolveReceiptsDirectory();
        private readonly Dictionary<(float Size, FontStyle Style), Font> _fontCache = new();
        private readonly System.Windows.Forms.Timer _slideInTimer;
        private readonly System.Windows.Forms.Timer _caretMoveTimer;
        private readonly Queue<Action> _receiptQueue = new();
        private readonly SoundPlayer? _cutSound;

        private TcpListener? _listener;
        private CancellationTokenSource? _listenerCancellation;
        private int _port = DefaultPort;
        private bool _isAnimating;
        private int _rememberedCaretPosition;

        // Window dragging (the form is borderless, so we move it ourselves).
        private bool _dragging;
        private Point _dragCursorPoint;
        private Point _dragFormPoint;

        /// <summary>Per-connection print state driven by the ESC/POS byte stream.</summary>
        private sealed class SessionState
        {
            public PrintStyle Style = PrintStyle.None;
            public bool ReverseVideo;
        }

        public Form1()
        {
            InitializeComponent();
            ApplyCommandLineArgs();

            richTextBoxReceipt.ForeColor = InkColor;
            richTextBoxReceipt.Font = GetReceiptFont(BaseFontSize, FontStyle.Regular);
            SetPaperHeight(PaperMinHeight);

            _slideInTimer = new System.Windows.Forms.Timer { Interval = 50 };
            _slideInTimer.Tick += SlideInTimer_Tick;

            _caretMoveTimer = new System.Windows.Forms.Timer { Interval = 10 };
            _caretMoveTimer.Tick += CaretMoveTimer_Tick;

            // The window is the printer artwork itself: borderless, shaped by
            // punching out the (black) area around the opaque pixels of the PNG.
            Image? printerImage = TryLoadImage(Path.Combine(AssetsDirectory, "printer.png"));
            FormBorderStyle = FormBorderStyle.None;
            if (printerImage is not null)
            {
                BackgroundImage = printerImage;
                BackgroundImageLayout = ImageLayout.Stretch;
                BackColor = Color.Black;
                TransparencyKey = Color.Black;
            }
            else
            {
                // Missing artwork: stay usable as a plain dark window.
                BackColor = Color.FromArgb(32, 36, 41);
                UpdateStatus("printer.png missing from Assets — running skinless");
            }

            pictureBoxTapeLabel.Image = TryLoadImage(Path.Combine(AssetsDirectory, "tape_label.png"));
            pictureBoxTapeLabel.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBoxTapeLabel.BackColor = Color.Transparent;

            // Prefer the crisp multi-resolution .ico when it sits beside the exe;
            // in a single-file publish it does not, so fall back to the icon
            // embedded in the executable itself (same art, via ApplicationIcon).
            try
            {
                string iconPath = Path.Combine(AssetsDirectory, "app_icon.ico");
                Icon = File.Exists(iconPath)
                    ? new Icon(iconPath)
                    : Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException)
            {
                // Keep the default window icon.
            }

            _cutSound = TryLoadSound(Path.Combine(AssetsDirectory, "quick_print_with_cut.wav"));

            MouseDown += Form_MouseDown;
            MouseMove += Form_MouseMove;
            MouseUp += Form_MouseUp;

            labelStatus.BackColor = Color.Transparent;
            labelInvisiblePower.BackColor = Color.Transparent;
            labelInvisiblePower.Click += (_, _) => Close();

            labelInvisibleFeed.BackColor = Color.Transparent;
            labelInvisibleFeed.Click += (_, _) =>
            {
                SetPaperHeight(PaperMinHeight);
                richTextBoxReceipt.Clear();
            };

            labelInvisibleSave.BackColor = Color.Transparent;
            labelInvisibleSave.Click += (_, _) => SaveReceiptAsPdf();

            textBoxPort.PlaceholderText = _port.ToString();
            textBoxIpAddress.Text = GetLocalIPAddress();

            StartSlideInAnimation();
            StartServer();
        }

        // ------------------------------------------------------------------
        // Startup
        // ------------------------------------------------------------------

        private void ApplyCommandLineArgs()
        {
            string[] args = Environment.GetCommandLineArgs();

            int nameIndex = Array.IndexOf(args, "--printerName");
            if (nameIndex > 0 && nameIndex < args.Length - 1)
                textBoxPrinterName.PlaceholderText = args[nameIndex + 1];

            int portIndex = Array.IndexOf(args, "--printerPort");
            if (portIndex > 0 && portIndex < args.Length - 1)
            {
                if (int.TryParse(args[portIndex + 1], out int port) && port is >= 1 and <= 65535)
                    _port = port;
                else
                    MessageBox.Show($"Invalid port number provided. Using default port {DefaultPort}.", "Mock Printer",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static Encoding CreateReceiptEncoding()
        {
            try
            {
                // IBM437: the classic receipt-printer code page (box drawing et al).
                return Encoding.GetEncoding(437);
            }
            catch (ArgumentException)
            {
                return Encoding.Latin1;
            }
        }

        private static string ResolveReceiptsDirectory()
        {
            string primary = Path.Combine(AppContext.BaseDirectory, "Receipts");
            try
            {
                Directory.CreateDirectory(primary);
                return primary;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                // Installed to a read-only location: fall back to local app data.
                string fallback = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "MockPrinter", "Receipts");
                Directory.CreateDirectory(fallback);
                return fallback;
            }
        }

        private static Image? TryLoadImage(string path)
        {
            try
            {
                return Image.FromFile(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or OutOfMemoryException)
            {
                return null;
            }
        }

        private static SoundPlayer? TryLoadSound(string path)
        {
            if (!File.Exists(path))
                return null;
            var player = new SoundPlayer(path);
            try
            {
                player.Load();
                return player;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
            {
                player.Dispose();
                return null;
            }
        }

        // ------------------------------------------------------------------
        // TCP server
        // ------------------------------------------------------------------

        private void StartServer()
        {
            try
            {
                _listenerCancellation = new CancellationTokenSource();
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();
                UpdateStatus($"Listening on port {_port}");
                _ = ListenForClientsAsync(_listener, _listenerCancellation.Token);
            }
            catch (SocketException)
            {
                _listener = null;
                UpdateStatus($"Port {_port} is unavailable");
            }
        }

        private void StopServer()
        {
            _listenerCancellation?.Cancel();
            _listenerCancellation?.Dispose();
            _listenerCancellation = null;
            _listener?.Stop();
            _listener = null;
        }

        private void RestartServer()
        {
            StopServer();
            StartServer();
        }

        private async Task ListenForClientsAsync(TcpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
                {
                    break; // listener stopped
                }
                _ = HandleClientAsync(client, token);
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken token)
        {
            // Concurrent clients are allowed and interleave into the same paper,
            // just like plugging two cables into one very confused printer.
            using (client)
            {
                var readBuffer = new byte[4096];
                var pending = new List<byte>();
                var state = new SessionState();
                try
                {
                    NetworkStream stream = client.GetStream();
                    int bytesRead;
                    while ((bytesRead = await stream.ReadAsync(readBuffer, token)) != 0)
                    {
                        pending.AddRange(new ArraySegment<byte>(readBuffer, 0, bytesRead));

                        // A command can straddle a network read boundary; process what is
                        // complete and keep the unfinished tail for the next read.
                        int consumed = ProcessBuffer(pending, state, endOfStream: false);
                        pending.RemoveRange(0, consumed);
                    }

                    if (pending.Count > 0)
                        ProcessBuffer(pending, state, endOfStream: true);
                }
                catch (OperationCanceledException) { /* shutting down */ }
                catch (IOException) { /* client disconnected mid-stream */ }
                catch (SocketException) { /* client reset */ }
                catch (ObjectDisposedException) { /* stream closed during shutdown */ }
            }
        }

        // ------------------------------------------------------------------
        // ESC/POS parsing
        // ------------------------------------------------------------------

        /// <summary>
        /// Renders all complete data in <paramref name="data"/> and returns how many
        /// bytes were consumed. Unconsumed bytes are an incomplete trailing command.
        /// </summary>
        private int ProcessBuffer(List<byte> data, SessionState state, bool endOfStream)
        {
            var run = new List<byte>();
            int i = 0;

            void FlushRun()
            {
                if (run.Count == 0)
                    return;
                AppendStyledRun(ReceiptEncoding.GetString(run.ToArray()), state.ReverseVideo);
                run.Clear();
            }

            while (i < data.Count)
            {
                byte b = data[i];
                if (b is EscPos.Esc or EscPos.Gs or EscPos.Dle)
                {
                    FlushRun();
                    int consumed = ExecuteCommand(data, i, state, endOfStream);
                    if (consumed == 0)
                        return i; // incomplete command: wait for more bytes
                    i += consumed;
                }
                else if (b == EscPos.Lf)
                {
                    if (state.ReverseVideo)
                    {
                        // Keep the line break out of the reverse-video run so the
                        // highlight does not bleed across the line boundary.
                        FlushRun();
                        AppendStyledRun("\n", reverse: false);
                    }
                    else
                    {
                        run.Add(b);
                    }
                    i++;
                }
                else if (b == EscPos.Cr || b == EscPos.Del || (b < 0x20 && b != EscPos.Tab))
                {
                    i++; // stray control byte: drop (CR is folded into LF handling)
                }
                else
                {
                    run.Add(b);
                    i++;
                }
            }

            FlushRun();
            return i;
        }

        /// <returns>
        /// Bytes consumed, or 0 when the command is incomplete and should be retried
        /// once more data arrives. At end of stream leftovers are swallowed.
        /// </returns>
        private int ExecuteCommand(List<byte> data, int i, SessionState state, bool endOfStream)
        {
            int remaining = data.Count - i;
            byte prefix = data[i];

            if (remaining < 2)
                return endOfStream ? remaining : 0;

            byte cmd = data[i + 1];

            if (prefix == EscPos.Esc)
            {
                switch (cmd)
                {
                    case EscPos.Initialize:
                        state.Style = PrintStyle.None;
                        state.ReverseVideo = false;
                        ApplyTextStyle(state);
                        ApplyAlignment(HorizontalAlignment.Left);
                        return 2;

                    case EscPos.SelectStyle:
                    case EscPos.Emphasize:
                    case EscPos.DoubleHeightToggle:
                    case EscPos.Alignment:
                    case EscPos.PrintColor:
                    case EscPos.FeedLines:
                    case EscPos.FeedUnits:
                    case EscPos.SelectCodePage:
                    case EscPos.SelectCharset:
                    case EscPos.Peripheral:
                        if (remaining < 3)
                            return endOfStream ? remaining : 0;
                        ExecuteEscCommand(cmd, data[i + 2], state);
                        return 3;

                    default:
                        return 2; // unrecognized ESC command: swallow instead of printing garbage
                }
            }

            if (prefix == EscPos.Gs)
            {
                switch (cmd)
                {
                    case EscPos.ReverseVideo:
                        if (remaining < 3)
                            return endOfStream ? remaining : 0;
                        state.ReverseVideo = (data[i + 2] & 1) == 1;
                        ApplyTextStyle(state);
                        return 3;

                    case EscPos.CharacterSize:
                        if (remaining < 3)
                            return endOfStream ? remaining : 0;
                        byte n = data[i + 2];
                        PrintStyle sized = state.Style & ~(PrintStyle.DoubleWidth | PrintStyle.DoubleHeight);
                        if ((n >> 4 & 0x0F) > 0)
                            sized |= PrintStyle.DoubleWidth;
                        if ((n & 0x0F) > 0)
                            sized |= PrintStyle.DoubleHeight;
                        state.Style = sized;
                        ApplyTextStyle(state);
                        return 3;

                    case EscPos.StatusEnable:
                        return remaining < 3 ? (endOfStream ? remaining : 0) : 3;

                    case EscPos.PaperCut:
                        if (remaining < 3)
                            return endOfStream ? remaining : 0;
                        byte m = data[i + 2];
                        bool hasFeedParameter = m is 65 or 66; // GS V A n / GS V B n
                        if (hasFeedParameter && remaining < 4)
                            return endOfStream ? remaining : 0;
                        HandleCut(state);
                        return hasFeedParameter ? 4 : 3;

                    default:
                        return 2;
                }
            }

            // DLE realtime commands: accepted, ignored (no status back-channel).
            if (cmd is EscPos.RealtimeStatus or EscPos.RealtimeRequest)
                return remaining < 3 ? (endOfStream ? remaining : 0) : 3;
            return 1; // stray DLE: drop the prefix byte alone
        }

        private void ExecuteEscCommand(byte cmd, byte n, SessionState state)
        {
            switch (cmd)
            {
                case EscPos.SelectStyle:
                    state.Style = (PrintStyle)n;
                    ApplyTextStyle(state);
                    break;

                case EscPos.Emphasize:
                    state.Style = (n & 1) == 1
                        ? state.Style | PrintStyle.Emphasized
                        : state.Style & ~PrintStyle.Emphasized;
                    ApplyTextStyle(state);
                    break;

                case EscPos.DoubleHeightToggle:
                    state.Style = (n & 1) == 1
                        ? state.Style | PrintStyle.DoubleHeight
                        : state.Style & ~PrintStyle.DoubleHeight;
                    ApplyTextStyle(state);
                    break;

                case EscPos.Alignment:
                    ApplyAlignment((Align)n switch
                    {
                        Align.Center => HorizontalAlignment.Center,
                        Align.Right => HorizontalAlignment.Right,
                        _ => HorizontalAlignment.Left,
                    });
                    break;

                case EscPos.PrintColor:
                    ApplyTextColor(n == 1 ? Color.Red : InkColor);
                    break;

                case EscPos.FeedLines:
                    FeedLines(n);
                    break;

                case EscPos.FeedUnits:
                    FeedLines(1);
                    break;

                // SelectCodePage, SelectCharset, Peripheral: accepted, ignored.
            }
        }

        private void HandleCut(SessionState state)
        {
            state.Style = PrintStyle.None;
            state.ReverseVideo = false;
            ApplyTextStyle(state);
            AppendStyledRun(CutMarker, reverse: false);

            SaveReceiptToFile();
            TriggerSlideInForNewReceipt();

            // Synchronous on purpose: the pause while the blade sound plays is
            // this connection's task, not the UI thread, and real printers pause too.
            try
            {
                _cutSound?.PlaySync();
            }
            catch (Exception)
            {
                // Sound is cosmetic; never let it take down a print job.
            }
        }

        // ------------------------------------------------------------------
        // Receipt rendering (all UI mutation funnels through OnUi)
        // ------------------------------------------------------------------

        private void OnUi(Action action)
        {
            if (IsDisposed || Disposing)
                return;
            if (InvokeRequired)
            {
                try
                {
                    Invoke(action);
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { } // window handle torn down mid-call
            }
            else
            {
                action();
            }
        }

        private Font GetReceiptFont(float size, FontStyle style)
        {
            if (!_fontCache.TryGetValue((size, style), out Font? font))
            {
                font = new Font(ReceiptFontFamily, size, style);
                _fontCache[(size, style)] = font;
            }
            return font;
        }

        private void ApplyTextStyle(SessionState state) => OnUi(() =>
        {
            FontStyle fontStyle = FontStyle.Regular;
            if (state.Style.HasFlag(PrintStyle.Bold))
                fontStyle |= FontStyle.Bold;
            if (state.Style.HasFlag(PrintStyle.Italic))
                fontStyle |= FontStyle.Italic;
            if (state.Style.HasFlag(PrintStyle.Underline))
                fontStyle |= FontStyle.Underline;

            float size = BaseFontSize;
            if (state.Style.HasFlag(PrintStyle.DoubleWidth))
                size *= 1.5f;
            if (state.Style.HasFlag(PrintStyle.DoubleHeight))
                size *= 1.5f;

            richTextBoxReceipt.SelectionFont = GetReceiptFont(size, fontStyle);
            if (!state.ReverseVideo)
            {
                richTextBoxReceipt.SelectionBackColor = richTextBoxReceipt.BackColor;
                richTextBoxReceipt.SelectionColor = InkColor;
            }
        });

        private void ApplyAlignment(HorizontalAlignment alignment) =>
            OnUi(() => richTextBoxReceipt.SelectionAlignment = alignment);

        private void ApplyTextColor(Color color) =>
            OnUi(() => richTextBoxReceipt.SelectionColor = color);

        private void AppendStyledRun(string text, bool reverse) => OnUi(() =>
        {
            if (reverse)
            {
                richTextBoxReceipt.SelectionBackColor = InkColor;
                richTextBoxReceipt.SelectionColor = richTextBoxReceipt.BackColor;
                richTextBoxReceipt.AppendText(text);
                richTextBoxReceipt.SelectionBackColor = richTextBoxReceipt.BackColor;
                richTextBoxReceipt.SelectionColor = InkColor;
            }
            else
            {
                richTextBoxReceipt.AppendText(text);
            }
        });

        private void FeedLines(int lineCount) => OnUi(() =>
        {
            richTextBoxReceipt.AppendText(new string('\n', lineCount));
            richTextBoxReceipt.ScrollToCaret();
        });

        private void SaveReceiptToFile()
        {
            try
            {
                string fileName = $"Receipt_{DateTime.Now:yyyyMMdd_HHmmss_fff}.txt";
                string filePath = Path.Combine(_receiptsDirectory, fileName);
                string content = "";
                OnUi(() => content = richTextBoxReceipt.Text);
                File.WriteAllText(filePath, content);
                UpdateStatus($"Saved {fileName}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                UpdateStatus("Could not save receipt");
            }
        }

        private void SaveReceiptAsPdf()
        {
            using var dialog = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf",
                Title = "Save PDF File",
                DefaultExt = "pdf",
                AddExtension = true,
                FileName = "Receipt.pdf",
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                ReceiptPdfExporter.Export(richTextBoxReceipt.Text, dialog.FileName);
                UpdateStatus($"Saved {Path.GetFileName(dialog.FileName)}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not save PDF: {ex.Message}", "Mock Printer",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateStatus(string status) => OnUi(() => labelStatus.Text = status);

        // ------------------------------------------------------------------
        // Paper animation
        // ------------------------------------------------------------------

        private void SetPaperHeight(int height)
        {
            richTextBoxReceipt.Height = height;
            richTextBoxReceipt.Top = PaperBottom - height;
        }

        private void StartSlideInAnimation()
        {
            _slideInTimer.Stop();
            SetPaperHeight(PaperMinHeight);
            _slideInTimer.Start();
        }

        private void SlideInTimer_Tick(object? sender, EventArgs e)
        {
            if (richTextBoxReceipt.Height < PaperMaxHeight)
            {
                SetPaperHeight(richTextBoxReceipt.Height + SlideStep);
            }
            else
            {
                _slideInTimer.Stop();
                StartMovingCaretToBottom();
                ProcessReceiptQueue();
            }
        }

        private void StartMovingCaretToBottom()
        {
            richTextBoxReceipt.SelectionStart = _rememberedCaretPosition;
            richTextBoxReceipt.SelectionLength = 0;
            _caretMoveTimer.Start();
        }

        private void CaretMoveTimer_Tick(object? sender, EventArgs e)
        {
            // Walks the caret to the end so the view follows the freshly printed
            // paper. Receipts that arrive mid-animation get a visible "feed" effect.
            if (richTextBoxReceipt.SelectionStart < richTextBoxReceipt.TextLength)
            {
                richTextBoxReceipt.SelectionStart++;
            }
            else
            {
                _caretMoveTimer.Stop();
            }
            richTextBoxReceipt.ScrollToCaret();
        }

        private void TriggerSlideInForNewReceipt()
        {
            OnUi(() =>
            {
                lock (_receiptQueue)
                {
                    _receiptQueue.Enqueue(() =>
                    {
                        _rememberedCaretPosition = richTextBoxReceipt.SelectionStart;
                        StartSlideInAnimation();
                    });

                    if (!_isAnimating)
                        ProcessReceiptQueue();
                }
            });
        }

        private void ProcessReceiptQueue()
        {
            lock (_receiptQueue)
            {
                if (_receiptQueue.Count > 0)
                {
                    _isAnimating = true;
                    _receiptQueue.Dequeue().Invoke();
                }
                else
                {
                    _isAnimating = false;
                }
            }
        }

        // ------------------------------------------------------------------
        // Window chrome behavior
        // ------------------------------------------------------------------

        private void Form_MouseDown(object? sender, MouseEventArgs e)
        {
            _dragging = true;
            _dragCursorPoint = Cursor.Position;
            _dragFormPoint = Location;
        }

        private void Form_MouseMove(object? sender, MouseEventArgs e)
        {
            if (_dragging)
            {
                Point diff = Point.Subtract(Cursor.Position, new Size(_dragCursorPoint));
                Location = Point.Add(_dragFormPoint, new Size(diff));
            }
        }

        private void Form_MouseUp(object? sender, MouseEventArgs e) => _dragging = false;

        private void TextBoxPrinterName_KeyPress(object? sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                richTextBoxReceipt.Focus();
                e.Handled = true;
            }
        }

        private void TextBoxPort_KeyPress(object? sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                richTextBoxReceipt.Focus(); // commits via Leave
                e.Handled = true;
            }
        }

        private void TextBoxPort_Leave(object? sender, EventArgs e)
        {
            if (int.TryParse(textBoxPort.Text.Trim(), out int port) && port is >= 1 and <= 65535)
            {
                if (port != _port)
                {
                    _port = port;
                    RestartServer();
                }
            }
            // The placeholder always shows the port actually in use.
            textBoxPort.Clear();
            textBoxPort.PlaceholderText = _port.ToString();
        }

        private static string GetLocalIPAddress()
        {
            try
            {
                var addresses = Dns.GetHostAddresses(Dns.GetHostName())
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.ToString())
                    .ToList();

                // Prefer the private-LAN address a POS client would actually reach.
                return addresses.FirstOrDefault(a => a.StartsWith("192.168.", StringComparison.Ordinal))
                    ?? addresses.FirstOrDefault()
                    ?? "127.0.0.1";
            }
            catch (SocketException)
            {
                return "127.0.0.1";
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            StopServer();
            _slideInTimer.Dispose();
            _caretMoveTimer.Dispose();
            _cutSound?.Dispose();
            BackgroundImage?.Dispose();
        }
    }
}
