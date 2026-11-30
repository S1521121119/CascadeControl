namespace MindMap.Dialogs
{
    partial class ModeSelectionModal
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
            this.btnNoteMode = new System.Windows.Forms.Button();
            this.btnTaskMode = new System.Windows.Forms.Button();
            this.SuspendLayout();
            // 
            // btnNoteMode
            // 
            this.btnNoteMode.Font = new System.Drawing.Font("Arial", 15.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.btnNoteMode.Location = new System.Drawing.Point(12, 12);
            this.btnNoteMode.Name = "btnNoteMode";
            this.btnNoteMode.Size = new System.Drawing.Size(167, 70);
            this.btnNoteMode.TabIndex = 0;
            this.btnNoteMode.Text = "Note Mode";
            this.btnNoteMode.UseVisualStyleBackColor = true;
            this.btnNoteMode.Click += new System.EventHandler(this.BtnNoteMode_Click);
            // 
            // btnTaskMode
            // 
            this.btnTaskMode.Font = new System.Drawing.Font("Arial", 15.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.btnTaskMode.Location = new System.Drawing.Point(189, 12);
            this.btnTaskMode.Name = "btnTaskMode";
            this.btnTaskMode.Size = new System.Drawing.Size(167, 70);
            this.btnTaskMode.TabIndex = 1;
            this.btnTaskMode.Text = "Task Mode";
            this.btnTaskMode.UseVisualStyleBackColor = true;
            this.btnTaskMode.Click += new System.EventHandler(this.BtnTaskMode_Click);
            // 
            // ModeSelectionModal
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(368, 94);
            this.ControlBox = false;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.Controls.Add(this.btnTaskMode);
            this.Controls.Add(this.btnNoteMode);
            this.Name = "ModeSelectionModal";
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Choose a Mode ...";
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Button btnNoteMode;
        private System.Windows.Forms.Button btnTaskMode;
    }
}