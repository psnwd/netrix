namespace Netrix.Forms
{
    partial class AdBlockForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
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
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.EnabledCheckBox = new System.Windows.Forms.CheckBox();
            this.InfoLabel = new System.Windows.Forms.Label();
            this.ScopeGroupBox = new System.Windows.Forms.GroupBox();
            this.ProxyScopeCheckBox = new System.Windows.Forms.CheckBox();
            this.DnsScopeCheckBox = new System.Windows.Forms.CheckBox();
            this.HostsScopeCheckBox = new System.Windows.Forms.CheckBox();
            this.ScopeHintLabel = new System.Windows.Forms.Label();
            this.SourcesGroupBox = new System.Windows.Forms.GroupBox();
            this.SourcesCheckedListBox = new System.Windows.Forms.CheckedListBox();
            this.SourceNameLabel = new System.Windows.Forms.Label();
            this.SourceNameTextBox = new System.Windows.Forms.TextBox();
            this.SourceUrlLabel = new System.Windows.Forms.Label();
            this.SourceUrlTextBox = new System.Windows.Forms.TextBox();
            this.AddSourceButton = new System.Windows.Forms.Button();
            this.RemoveSourceButton = new System.Windows.Forms.Button();
            this.ResetSourcesButton = new System.Windows.Forms.Button();
            this.UpdateNowButton = new System.Windows.Forms.Button();
            this.AllowGroupBox = new System.Windows.Forms.GroupBox();
            this.AllowTextBox = new System.Windows.Forms.TextBox();
            this.UpdateGroupBox = new System.Windows.Forms.GroupBox();
            this.UpdateOnStartCheckBox = new System.Windows.Forms.CheckBox();
            this.AutoUpdateCheckBox = new System.Windows.Forms.CheckBox();
            this.IntervalHoursLabel = new System.Windows.Forms.Label();
            this.IntervalHoursTextBox = new System.Windows.Forms.TextBox();
            this.DailyUpdateCheckBox = new System.Windows.Forms.CheckBox();
            this.DailyTimeTextBox = new System.Windows.Forms.TextBox();
            this.NextUpdateLabel = new System.Windows.Forms.Label();
            this.StatusLabel = new System.Windows.Forms.Label();
            this.OpenFolderButton = new System.Windows.Forms.Button();
            this.SaveButton = new System.Windows.Forms.Button();
            this.CloseButton = new System.Windows.Forms.Button();
            this.ScopeGroupBox.SuspendLayout();
            this.SourcesGroupBox.SuspendLayout();
            this.AllowGroupBox.SuspendLayout();
            this.UpdateGroupBox.SuspendLayout();
            this.SuspendLayout();
            // 
            // EnabledCheckBox
            // 
            this.EnabledCheckBox.AutoSize = true;
            this.EnabledCheckBox.Location = new System.Drawing.Point(16, 14);
            this.EnabledCheckBox.Name = "EnabledCheckBox";
            this.EnabledCheckBox.Size = new System.Drawing.Size(123, 21);
            this.EnabledCheckBox.TabIndex = 0;
            this.EnabledCheckBox.Text = "Enable ad blocker";
            this.EnabledCheckBox.UseVisualStyleBackColor = true;
            // 
            // InfoLabel
            // 
            this.InfoLabel.Location = new System.Drawing.Point(16, 40);
            this.InfoLabel.Name = "InfoLabel";
            this.InfoLabel.Size = new System.Drawing.Size(568, 32);
            this.InfoLabel.TabIndex = 1;
            this.InfoLabel.Text = "Blocks ad, tracker and malware domains. Lists are downloaded from public GitHub projects and cached in data\\adblock\\domains.txt. DNS blocking answers NXDOMAIN inside Netrix, so list size does not matter.";
            // 
            // ScopeGroupBox
            // 
            this.ScopeGroupBox.Controls.Add(this.ProxyScopeCheckBox);
            this.ScopeGroupBox.Controls.Add(this.DnsScopeCheckBox);
            this.ScopeGroupBox.Controls.Add(this.HostsScopeCheckBox);
            this.ScopeGroupBox.Controls.Add(this.ScopeHintLabel);
            this.ScopeGroupBox.Location = new System.Drawing.Point(16, 78);
            this.ScopeGroupBox.Name = "ScopeGroupBox";
            this.ScopeGroupBox.Size = new System.Drawing.Size(568, 116);
            this.ScopeGroupBox.TabIndex = 2;
            this.ScopeGroupBox.TabStop = false;
            this.ScopeGroupBox.Text = "Apply to";
            // 
            // ProxyScopeCheckBox
            // 
            this.ProxyScopeCheckBox.AutoSize = true;
            this.ProxyScopeCheckBox.Location = new System.Drawing.Point(12, 22);
            this.ProxyScopeCheckBox.Name = "ProxyScopeCheckBox";
            this.ProxyScopeCheckBox.Size = new System.Drawing.Size(268, 21);
            this.ProxyScopeCheckBox.TabIndex = 0;
            this.ProxyScopeCheckBox.Text = "Traffic through this proxy (host:port)";
            this.ProxyScopeCheckBox.UseVisualStyleBackColor = true;
            // 
            // DnsScopeCheckBox
            // 
            this.DnsScopeCheckBox.AutoSize = true;
            this.DnsScopeCheckBox.Location = new System.Drawing.Point(12, 46);
            this.DnsScopeCheckBox.Name = "DnsScopeCheckBox";
            this.DnsScopeCheckBox.Size = new System.Drawing.Size(320, 21);
            this.DnsScopeCheckBox.TabIndex = 1;
            this.DnsScopeCheckBox.Text = "This PC through Netrix DNS (every app in TUN mode)";
            this.DnsScopeCheckBox.UseVisualStyleBackColor = true;
            // 
            // HostsScopeCheckBox
            // 
            this.HostsScopeCheckBox.AutoSize = true;
            this.HostsScopeCheckBox.Location = new System.Drawing.Point(12, 70);
            this.HostsScopeCheckBox.Name = "HostsScopeCheckBox";
            this.HostsScopeCheckBox.Size = new System.Drawing.Size(250, 21);
            this.HostsScopeCheckBox.TabIndex = 2;
            this.HostsScopeCheckBox.Text = "This PC (Windows hosts file)";
            this.HostsScopeCheckBox.UseVisualStyleBackColor = true;
            // 
            // ScopeHintLabel
            // 
            this.ScopeHintLabel.AutoSize = false;
            this.ScopeHintLabel.Font = new System.Drawing.Font("Segoe UI", 8.25F);
            this.ScopeHintLabel.ForeColor = System.Drawing.SystemColors.GrayText;
            this.ScopeHintLabel.Location = new System.Drawing.Point(12, 93);
            this.ScopeHintLabel.Name = "ScopeHintLabel";
            this.ScopeHintLabel.Size = new System.Drawing.Size(544, 18);
            this.ScopeHintLabel.TabIndex = 3;
            this.ScopeHintLabel.Text = "Proxy and DNS scope apply on the next Start. The hosts file is rewritten as soon as you save.";
            // 
            // SourcesGroupBox
            // 
            this.SourcesGroupBox.Controls.Add(this.SourcesCheckedListBox);
            this.SourcesGroupBox.Controls.Add(this.SourceNameLabel);
            this.SourcesGroupBox.Controls.Add(this.SourceNameTextBox);
            this.SourcesGroupBox.Controls.Add(this.SourceUrlLabel);
            this.SourcesGroupBox.Controls.Add(this.SourceUrlTextBox);
            this.SourcesGroupBox.Controls.Add(this.AddSourceButton);
            this.SourcesGroupBox.Controls.Add(this.RemoveSourceButton);
            this.SourcesGroupBox.Controls.Add(this.ResetSourcesButton);
            this.SourcesGroupBox.Controls.Add(this.UpdateNowButton);
            this.SourcesGroupBox.Location = new System.Drawing.Point(16, 200);
            this.SourcesGroupBox.Name = "SourcesGroupBox";
            this.SourcesGroupBox.Size = new System.Drawing.Size(568, 226);
            this.SourcesGroupBox.TabIndex = 3;
            this.SourcesGroupBox.TabStop = false;
            this.SourcesGroupBox.Text = "Block lists";
            // 
            // SourcesCheckedListBox
            // 
            this.SourcesCheckedListBox.CheckOnClick = true;
            this.SourcesCheckedListBox.FormattingEnabled = true;
            this.SourcesCheckedListBox.IntegralHeight = false;
            this.SourcesCheckedListBox.Location = new System.Drawing.Point(12, 24);
            this.SourcesCheckedListBox.Name = "SourcesCheckedListBox";
            this.SourcesCheckedListBox.Size = new System.Drawing.Size(336, 190);
            this.SourcesCheckedListBox.TabIndex = 0;
            this.SourcesCheckedListBox.ItemCheck += new System.Windows.Forms.ItemCheckEventHandler(this.SourcesCheckedListBox_ItemCheck);
            // 
            // SourceNameLabel
            // 
            this.SourceNameLabel.AutoSize = true;
            this.SourceNameLabel.Location = new System.Drawing.Point(360, 24);
            this.SourceNameLabel.Name = "SourceNameLabel";
            this.SourceNameLabel.Size = new System.Drawing.Size(39, 17);
            this.SourceNameLabel.TabIndex = 1;
            this.SourceNameLabel.Text = "Name";
            // 
            // SourceNameTextBox
            // 
            this.SourceNameTextBox.Location = new System.Drawing.Point(360, 42);
            this.SourceNameTextBox.Name = "SourceNameTextBox";
            this.SourceNameTextBox.Size = new System.Drawing.Size(196, 23);
            this.SourceNameTextBox.TabIndex = 2;
            // 
            // SourceUrlLabel
            // 
            this.SourceUrlLabel.AutoSize = true;
            this.SourceUrlLabel.Location = new System.Drawing.Point(360, 70);
            this.SourceUrlLabel.Name = "SourceUrlLabel";
            this.SourceUrlLabel.Size = new System.Drawing.Size(53, 17);
            this.SourceUrlLabel.TabIndex = 3;
            this.SourceUrlLabel.Text = "List URL";
            // 
            // SourceUrlTextBox
            // 
            this.SourceUrlTextBox.Location = new System.Drawing.Point(360, 88);
            this.SourceUrlTextBox.Name = "SourceUrlTextBox";
            this.SourceUrlTextBox.Size = new System.Drawing.Size(196, 23);
            this.SourceUrlTextBox.TabIndex = 4;
            // 
            // AddSourceButton
            // 
            this.AddSourceButton.Location = new System.Drawing.Point(360, 118);
            this.AddSourceButton.Name = "AddSourceButton";
            this.AddSourceButton.Size = new System.Drawing.Size(196, 26);
            this.AddSourceButton.TabIndex = 5;
            this.AddSourceButton.Text = "Add or update";
            this.AddSourceButton.UseVisualStyleBackColor = true;
            this.AddSourceButton.Click += new System.EventHandler(this.AddSourceButton_Click);
            // 
            // RemoveSourceButton
            // 
            this.RemoveSourceButton.Location = new System.Drawing.Point(360, 150);
            this.RemoveSourceButton.Name = "RemoveSourceButton";
            this.RemoveSourceButton.Size = new System.Drawing.Size(94, 26);
            this.RemoveSourceButton.TabIndex = 6;
            this.RemoveSourceButton.Text = "Remove";
            this.RemoveSourceButton.UseVisualStyleBackColor = true;
            this.RemoveSourceButton.Click += new System.EventHandler(this.RemoveSourceButton_Click);
            // 
            // ResetSourcesButton
            // 
            this.ResetSourcesButton.Location = new System.Drawing.Point(462, 150);
            this.ResetSourcesButton.Name = "ResetSourcesButton";
            this.ResetSourcesButton.Size = new System.Drawing.Size(94, 26);
            this.ResetSourcesButton.TabIndex = 7;
            this.ResetSourcesButton.Text = "Defaults";
            this.ResetSourcesButton.UseVisualStyleBackColor = true;
            this.ResetSourcesButton.Click += new System.EventHandler(this.ResetSourcesButton_Click);
            // 
            // UpdateNowButton
            // 
            this.UpdateNowButton.Location = new System.Drawing.Point(360, 184);
            this.UpdateNowButton.Name = "UpdateNowButton";
            this.UpdateNowButton.Size = new System.Drawing.Size(196, 30);
            this.UpdateNowButton.TabIndex = 8;
            this.UpdateNowButton.Text = "Update list now";
            this.UpdateNowButton.UseVisualStyleBackColor = true;
            this.UpdateNowButton.Click += new System.EventHandler(this.UpdateNowButton_Click);
            // 
            // 
            // AllowGroupBox
            // 
            this.AllowGroupBox.Controls.Add(this.AllowTextBox);
            this.AllowGroupBox.Location = new System.Drawing.Point(16, 432);
            this.AllowGroupBox.Name = "AllowGroupBox";
            this.AllowGroupBox.Size = new System.Drawing.Size(568, 84);
            this.AllowGroupBox.TabIndex = 4;
            this.AllowGroupBox.TabStop = false;
            this.AllowGroupBox.Text = "Never block (one domain per line)";
            // 
            // AllowTextBox
            // 
            this.AllowTextBox.AcceptsReturn = true;
            this.AllowTextBox.Location = new System.Drawing.Point(12, 24);
            this.AllowTextBox.Multiline = true;
            this.AllowTextBox.Name = "AllowTextBox";
            this.AllowTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.AllowTextBox.Size = new System.Drawing.Size(544, 48);
            this.AllowTextBox.TabIndex = 0;
            // 
            // UpdateGroupBox
            // 
            this.UpdateGroupBox.Controls.Add(this.UpdateOnStartCheckBox);
            this.UpdateGroupBox.Controls.Add(this.AutoUpdateCheckBox);
            this.UpdateGroupBox.Controls.Add(this.IntervalHoursLabel);
            this.UpdateGroupBox.Controls.Add(this.IntervalHoursTextBox);
            this.UpdateGroupBox.Controls.Add(this.DailyUpdateCheckBox);
            this.UpdateGroupBox.Controls.Add(this.DailyTimeTextBox);
            this.UpdateGroupBox.Controls.Add(this.NextUpdateLabel);
            this.UpdateGroupBox.Location = new System.Drawing.Point(16, 522);
            this.UpdateGroupBox.Name = "UpdateGroupBox";
            this.UpdateGroupBox.Size = new System.Drawing.Size(568, 96);
            this.UpdateGroupBox.TabIndex = 4;
            this.UpdateGroupBox.TabStop = false;
            this.UpdateGroupBox.Text = "Auto update";
            // 
            // UpdateOnStartCheckBox
            // 
            this.UpdateOnStartCheckBox.AutoSize = true;
            this.UpdateOnStartCheckBox.Location = new System.Drawing.Point(12, 22);
            this.UpdateOnStartCheckBox.Name = "UpdateOnStartCheckBox";
            this.UpdateOnStartCheckBox.Size = new System.Drawing.Size(215, 21);
            this.UpdateOnStartCheckBox.TabIndex = 0;
            this.UpdateOnStartCheckBox.Text = "Update when Netrix opens";
            this.UpdateOnStartCheckBox.UseVisualStyleBackColor = true;
            // 
            // AutoUpdateCheckBox
            // 
            this.AutoUpdateCheckBox.AutoSize = true;
            this.AutoUpdateCheckBox.Location = new System.Drawing.Point(300, 22);
            this.AutoUpdateCheckBox.Name = "AutoUpdateCheckBox";
            this.AutoUpdateCheckBox.Size = new System.Drawing.Size(207, 21);
            this.AutoUpdateCheckBox.TabIndex = 1;
            this.AutoUpdateCheckBox.Text = "Update the list automatically";
            this.AutoUpdateCheckBox.UseVisualStyleBackColor = true;
            // 
            // IntervalHoursLabel
            // 
            this.IntervalHoursLabel.AutoSize = true;
            this.IntervalHoursLabel.Location = new System.Drawing.Point(12, 50);
            this.IntervalHoursLabel.Name = "IntervalHoursLabel";
            this.IntervalHoursLabel.Size = new System.Drawing.Size(94, 17);
            this.IntervalHoursLabel.TabIndex = 1;
            this.IntervalHoursLabel.Text = "Every (hours)";
            // 
            // IntervalHoursTextBox
            // 
            this.IntervalHoursTextBox.Location = new System.Drawing.Point(112, 47);
            this.IntervalHoursTextBox.Name = "IntervalHoursTextBox";
            this.IntervalHoursTextBox.Size = new System.Drawing.Size(50, 23);
            this.IntervalHoursTextBox.TabIndex = 2;
            this.IntervalHoursTextBox.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            // 
            // DailyUpdateCheckBox
            // 
            this.DailyUpdateCheckBox.AutoSize = true;
            this.DailyUpdateCheckBox.Location = new System.Drawing.Point(200, 49);
            this.DailyUpdateCheckBox.Name = "DailyUpdateCheckBox";
            this.DailyUpdateCheckBox.Size = new System.Drawing.Size(90, 21);
            this.DailyUpdateCheckBox.TabIndex = 3;
            this.DailyUpdateCheckBox.Text = "or daily at";
            this.DailyUpdateCheckBox.UseVisualStyleBackColor = true;
            // 
            // DailyTimeTextBox
            // 
            this.DailyTimeTextBox.Location = new System.Drawing.Point(296, 47);
            this.DailyTimeTextBox.Name = "DailyTimeTextBox";
            this.DailyTimeTextBox.Size = new System.Drawing.Size(56, 23);
            this.DailyTimeTextBox.TabIndex = 4;
            this.DailyTimeTextBox.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            // 
            // NextUpdateLabel
            // 
            this.NextUpdateLabel.AutoSize = true;
            this.NextUpdateLabel.ForeColor = System.Drawing.SystemColors.GrayText;
            this.NextUpdateLabel.Location = new System.Drawing.Point(12, 74);
            this.NextUpdateLabel.Name = "NextUpdateLabel";
            this.NextUpdateLabel.Size = new System.Drawing.Size(0, 17);
            this.NextUpdateLabel.TabIndex = 5;
            // 
            // StatusLabel
            // 
            this.StatusLabel.Font = new System.Drawing.Font("Segoe UI", 8.25F);
            this.StatusLabel.Location = new System.Drawing.Point(16, 624);
            this.StatusLabel.Name = "StatusLabel";
            this.StatusLabel.Size = new System.Drawing.Size(568, 52);
            this.StatusLabel.TabIndex = 5;
            // 
            // OpenFolderButton
            // 
            this.OpenFolderButton.Location = new System.Drawing.Point(16, 680);
            this.OpenFolderButton.Name = "OpenFolderButton";
            this.OpenFolderButton.Size = new System.Drawing.Size(130, 28);
            this.OpenFolderButton.TabIndex = 6;
            this.OpenFolderButton.Text = "Open list folder";
            this.OpenFolderButton.UseVisualStyleBackColor = true;
            this.OpenFolderButton.Click += new System.EventHandler(this.OpenFolderButton_Click);
            // 
            // SaveButton
            // 
            this.SaveButton.Location = new System.Drawing.Point(420, 680);
            this.SaveButton.Name = "SaveButton";
            this.SaveButton.Size = new System.Drawing.Size(78, 28);
            this.SaveButton.TabIndex = 7;
            this.SaveButton.Text = "Save";
            this.SaveButton.UseVisualStyleBackColor = true;
            this.SaveButton.Click += new System.EventHandler(this.SaveButton_Click);
            // 
            // CloseButton
            // 
            this.CloseButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.CloseButton.Location = new System.Drawing.Point(504, 680);
            this.CloseButton.Name = "CloseButton";
            this.CloseButton.Size = new System.Drawing.Size(78, 28);
            this.CloseButton.TabIndex = 8;
            this.CloseButton.Text = "Close";
            this.CloseButton.UseVisualStyleBackColor = true;
            // 
            // AdBlockForm
            // 
            this.AcceptButton = this.SaveButton;
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.CloseButton;
            this.ClientSize = new System.Drawing.Size(600, 720);
            this.Controls.Add(this.EnabledCheckBox);
            this.Controls.Add(this.InfoLabel);
            this.Controls.Add(this.ScopeGroupBox);
            this.Controls.Add(this.SourcesGroupBox);
            this.Controls.Add(this.AllowGroupBox);
            this.Controls.Add(this.UpdateGroupBox);
            this.Controls.Add(this.StatusLabel);
            this.Controls.Add(this.OpenFolderButton);
            this.Controls.Add(this.SaveButton);
            this.Controls.Add(this.CloseButton);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "AdBlockForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Ad Blocker";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.AdBlockForm_FormClosing);
            this.ScopeGroupBox.ResumeLayout(false);
            this.ScopeGroupBox.PerformLayout();
            this.SourcesGroupBox.ResumeLayout(false);
            this.SourcesGroupBox.PerformLayout();
            this.UpdateGroupBox.ResumeLayout(false);
            this.UpdateGroupBox.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.CheckBox EnabledCheckBox;
        private System.Windows.Forms.Label InfoLabel;
        private System.Windows.Forms.GroupBox ScopeGroupBox;
        private System.Windows.Forms.CheckBox ProxyScopeCheckBox;
        private System.Windows.Forms.CheckBox DnsScopeCheckBox;
        private System.Windows.Forms.CheckBox HostsScopeCheckBox;
        private System.Windows.Forms.Label ScopeHintLabel;
        private System.Windows.Forms.GroupBox SourcesGroupBox;
        private System.Windows.Forms.GroupBox AllowGroupBox;
        private System.Windows.Forms.TextBox AllowTextBox;
        private System.Windows.Forms.CheckedListBox SourcesCheckedListBox;
        private System.Windows.Forms.Label SourceNameLabel;
        private System.Windows.Forms.TextBox SourceNameTextBox;
        private System.Windows.Forms.Label SourceUrlLabel;
        private System.Windows.Forms.TextBox SourceUrlTextBox;
        private System.Windows.Forms.Button AddSourceButton;
        private System.Windows.Forms.Button RemoveSourceButton;
        private System.Windows.Forms.Button ResetSourcesButton;
        private System.Windows.Forms.Button UpdateNowButton;
        private System.Windows.Forms.GroupBox UpdateGroupBox;
        private System.Windows.Forms.CheckBox UpdateOnStartCheckBox;
        private System.Windows.Forms.CheckBox AutoUpdateCheckBox;
        private System.Windows.Forms.Label IntervalHoursLabel;
        private System.Windows.Forms.TextBox IntervalHoursTextBox;
        private System.Windows.Forms.CheckBox DailyUpdateCheckBox;
        private System.Windows.Forms.TextBox DailyTimeTextBox;
        private System.Windows.Forms.Label NextUpdateLabel;
        private System.Windows.Forms.Label StatusLabel;
        private System.Windows.Forms.Button OpenFolderButton;
        private System.Windows.Forms.Button SaveButton;
        private System.Windows.Forms.Button CloseButton;
    }
}
