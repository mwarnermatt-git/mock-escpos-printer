namespace MockPrinter
{
    /// <summary>
    /// The subset of ESC/POS bytes this mock understands.
    /// Reference: https://download4.epson.biz/sec_pubs/pos/reference_en/escpos/
    /// </summary>
    internal static class EscPos
    {
        public const byte Esc = 0x1B;
        public const byte Gs = 0x1D;
        public const byte Dle = 0x10;
        public const byte Lf = 0x0A;
        public const byte Cr = 0x0D;
        public const byte Tab = 0x09;
        public const byte Del = 0x7F;

        // ESC-prefixed commands.
        public const byte Initialize = 0x40;         // ESC @
        public const byte SelectStyle = 0x21;        // ESC ! n   master style select
        public const byte Emphasize = 0x45;          // ESC E n   rendered double-size, see PrintStyle
        public const byte DoubleHeightToggle = 0x10; // ESC DLE n nonstandard, kept for legacy clients
        public const byte Alignment = 0x61;          // ESC a n
        public const byte PrintColor = 0x72;         // ESC r n
        public const byte FeedLines = 0x64;          // ESC d n
        public const byte FeedUnits = 0x4A;          // ESC J n   rendered as a single line feed
        public const byte SelectCodePage = 0x74;     // ESC t n   accepted, ignored (always CP437)
        public const byte SelectCharset = 0x52;      // ESC R n   accepted, ignored
        public const byte Peripheral = 0x3D;         // ESC = n   accepted, ignored

        // GS-prefixed commands.
        public const byte ReverseVideo = 0x42;       // GS B n
        public const byte PaperCut = 0x56;           // GS V m [n]
        public const byte CharacterSize = 0x21;      // GS ! n
        public const byte StatusEnable = 0x61;       // GS a n    accepted, ignored

        // DLE-prefixed realtime commands (accepted, ignored: no status back-channel).
        public const byte RealtimeStatus = 0x04;     // DLE EOT n
        public const byte RealtimeRequest = 0x05;    // DLE ENQ n
    }

    internal enum Align : byte
    {
        Left = 0x00,
        Center = 0x01,
        Right = 0x02,
    }

    /// <summary>Bit flags of the ESC ! master style byte.</summary>
    [Flags]
    internal enum PrintStyle : byte
    {
        None = 0,
        FontB = 1 << 0,
        Proportional = 1 << 1,
        Condensed = 1 << 2,
        Bold = 1 << 3,
        DoubleHeight = 1 << 4,
        DoubleWidth = 1 << 5,
        Italic = 1 << 6,
        Underline = 1 << 7,

        /// <summary>
        /// Nonstandard: real printers treat ESC E as bold, but this mock renders it
        /// double-size to match the POS client it was originally built against.
        /// </summary>
        Emphasized = DoubleHeight | DoubleWidth,
    }
}
