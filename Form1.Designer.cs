namespace MockPrinter
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            toolTip = new ToolTip(components);
            richTextBoxReceipt = new RichTextBox();
            labelStatus = new Label();
            labelInvisiblePower = new Label();
            pictureBoxTapeLabel = new PictureBox();
            textBoxPrinterName = new TextBox();
            textBoxPort = new TextBox();
            textBoxIpAddress = new TextBox();
            labelInvisibleFeed = new Label();
            labelInvisibleSave = new Label();
            ((System.ComponentModel.ISupportInitialize)pictureBoxTapeLabel).BeginInit();
            SuspendLayout();
            //
            // richTextBoxReceipt
            //
            richTextBoxReceipt.Anchor = AnchorStyles.Bottom;
            richTextBoxReceipt.BackColor = Color.White;
            richTextBoxReceipt.BorderStyle = BorderStyle.None;
            richTextBoxReceipt.DetectUrls = false;
            richTextBoxReceipt.Location = new Point(293, 295);
            richTextBoxReceipt.Name = "richTextBoxReceipt";
            richTextBoxReceipt.Size = new Size(484, 50);
            richTextBoxReceipt.TabIndex = 0;
            richTextBoxReceipt.Text = "";
            //
            // labelStatus
            //
            labelStatus.AutoSize = true;
            labelStatus.ForeColor = Color.FromArgb(142, 149, 156);
            labelStatus.Location = new Point(140, 712);
            labelStatus.Name = "labelStatus";
            labelStatus.Size = new Size(0, 15);
            labelStatus.TabIndex = 1;
            //
            // labelInvisiblePower
            //
            labelInvisiblePower.AutoSize = true;
            labelInvisiblePower.Cursor = Cursors.Hand;
            labelInvisiblePower.Location = new Point(809, 624);
            labelInvisiblePower.MinimumSize = new Size(100, 45);
            labelInvisiblePower.Name = "labelInvisiblePower";
            labelInvisiblePower.Size = new Size(100, 45);
            labelInvisiblePower.TabIndex = 4;
            toolTip.SetToolTip(labelInvisiblePower, "Power — close the printer");
            //
            // pictureBoxTapeLabel
            //
            pictureBoxTapeLabel.Location = new Point(138, 562);
            pictureBoxTapeLabel.Name = "pictureBoxTapeLabel";
            pictureBoxTapeLabel.Size = new Size(187, 123);
            pictureBoxTapeLabel.TabIndex = 5;
            pictureBoxTapeLabel.TabStop = false;
            //
            // textBoxPrinterName
            //
            textBoxPrinterName.BackColor = Color.LightGray;
            textBoxPrinterName.BorderStyle = BorderStyle.FixedSingle;
            textBoxPrinterName.ForeColor = Color.Black;
            textBoxPrinterName.Location = new Point(165, 581);
            textBoxPrinterName.Name = "textBoxPrinterName";
            textBoxPrinterName.PlaceholderText = "Printer name";
            textBoxPrinterName.Size = new Size(141, 23);
            textBoxPrinterName.TabIndex = 6;
            textBoxPrinterName.KeyPress += TextBoxPrinterName_KeyPress;
            //
            // textBoxPort
            //
            textBoxPort.BackColor = Color.LightGray;
            textBoxPort.BorderStyle = BorderStyle.FixedSingle;
            textBoxPort.ForeColor = Color.Black;
            textBoxPort.Location = new Point(165, 610);
            textBoxPort.Name = "textBoxPort";
            textBoxPort.Size = new Size(141, 23);
            textBoxPort.TabIndex = 7;
            toolTip.SetToolTip(textBoxPort, "Listening port — press Enter to apply");
            textBoxPort.KeyPress += TextBoxPort_KeyPress;
            textBoxPort.Leave += TextBoxPort_Leave;
            //
            // textBoxIpAddress
            //
            textBoxIpAddress.BackColor = Color.LightGray;
            textBoxIpAddress.BorderStyle = BorderStyle.None;
            textBoxIpAddress.Location = new Point(165, 639);
            textBoxIpAddress.Name = "textBoxIpAddress";
            textBoxIpAddress.ReadOnly = true;
            textBoxIpAddress.Size = new Size(141, 16);
            textBoxIpAddress.TabIndex = 8;
            textBoxIpAddress.TabStop = false;
            toolTip.SetToolTip(textBoxIpAddress, "This machine's LAN address");
            //
            // labelInvisibleFeed
            //
            labelInvisibleFeed.AutoSize = true;
            labelInvisibleFeed.Cursor = Cursors.Hand;
            labelInvisibleFeed.Location = new Point(858, 205);
            labelInvisibleFeed.MinimumSize = new Size(140, 112);
            labelInvisibleFeed.Name = "labelInvisibleFeed";
            labelInvisibleFeed.Size = new Size(140, 112);
            labelInvisibleFeed.TabIndex = 9;
            toolTip.SetToolTip(labelInvisibleFeed, "Feed — tear off and clear the paper");
            //
            // labelInvisibleSave
            //
            labelInvisibleSave.AutoSize = true;
            labelInvisibleSave.Cursor = Cursors.Hand;
            labelInvisibleSave.Location = new Point(858, 150);
            labelInvisibleSave.MinimumSize = new Size(140, 44);
            labelInvisibleSave.Name = "labelInvisibleSave";
            labelInvisibleSave.Size = new Size(140, 44);
            labelInvisibleSave.TabIndex = 10;
            toolTip.SetToolTip(labelInvisibleSave, "Save the receipt as a PDF");
            //
            // Form1
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1110, 799);
            Controls.Add(labelInvisibleSave);
            Controls.Add(labelInvisibleFeed);
            Controls.Add(textBoxIpAddress);
            Controls.Add(textBoxPort);
            Controls.Add(textBoxPrinterName);
            Controls.Add(pictureBoxTapeLabel);
            Controls.Add(labelInvisiblePower);
            Controls.Add(labelStatus);
            Controls.Add(richTextBoxReceipt);
            Name = "Form1";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Mock Printer";
            ((System.ComponentModel.ISupportInitialize)pictureBoxTapeLabel).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private ToolTip toolTip;
        private RichTextBox richTextBoxReceipt;
        private Label labelStatus;
        private Label labelInvisiblePower;
        private PictureBox pictureBoxTapeLabel;
        private TextBox textBoxPrinterName;
        private TextBox textBoxPort;
        private TextBox textBoxIpAddress;
        private Label labelInvisibleFeed;
        private Label labelInvisibleSave;
    }
}
