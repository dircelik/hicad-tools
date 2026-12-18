using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace OpenSinglepartRibbonV3
{
    public static class ToolTheme
    {
        public static readonly Color Ink = Color.FromArgb(21, 45, 60);
        public static readonly Color Muted = Color.FromArgb(92, 112, 125);
        public static readonly Color Accent = Color.FromArgb(0, 125, 139);
        public static readonly Color Background = Color.FromArgb(242, 246, 248);
        public static readonly Color Line = Color.FromArgb(216, 226, 232);
        public static Label Label(string text, float size, bool bold)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Ink,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), BackColor = Color.Transparent };
        }
        public static GraphicsPath Rounded(RectangleF box, float radius)
        {
            var p = new GraphicsPath(); float d = radius * 2;
            p.AddArc(box.X, box.Y, d, d, 180, 90); p.AddArc(box.Right-d, box.Y, d, d, 270, 90);
            p.AddArc(box.Right-d, box.Bottom-d, d, d, 0, 90); p.AddArc(box.X, box.Bottom-d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }
    public sealed class ToolButton : Button
    {
        public bool Primary;
        private bool hover;
        public ToolButton(string text, bool primary)
        {
            Text=text; Primary=primary; FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
            UseVisualStyleBackColor=false;
            Font=new Font("Segoe UI", 10, FontStyle.Bold); Cursor=Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AccessibleName=text;
        }
        protected override void OnMouseEnter(EventArgs e) { hover=true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover=false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent==null?ToolTheme.Background:Parent.BackColor);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=!Enabled?ToolTheme.Line:Primary?(hover?Color.FromArgb(0,105,120):ToolTheme.Accent):(hover?Color.FromArgb(228,238,242):Color.White);
            using(var path=ToolTheme.Rounded(new RectangleF(1,1,Width-3,Height-3),7))
            using(var brush=new SolidBrush(fill))
            using(var pen=new Pen(Primary?fill:ToolTheme.Line)) { e.Graphics.FillPath(brush,path); e.Graphics.DrawPath(pen,path); }
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Enabled?(Primary?Color.White:ToolTheme.Ink):ToolTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(6,6,Width-12,Height-12));
        }
    }
    public sealed class DrawingPanel : Form
    {
        public const string PanelName="OpenSeparateDrawingModernPanel";
        private readonly FolderSettings settings;
        private readonly TextBox pathBox;
        private readonly Label statusTitle, statusText;
        private readonly ToolButton change, open;
        public event EventHandler OpenRequested;
        public string Folder { get; private set; }
        public bool Busy { get; private set; }

        public DrawingPanel(FolderSettings store)
        {
            settings=store; Name=PanelName; Text="Open Seperate Drawing";
            Font=new Font("Segoe UI",10); AutoScaleMode=AutoScaleMode.Font;
            ClientSize=new Size(550,394); MinimumSize=new Size(550,430); MaximumSize=new Size(950,430);
            BackColor=ToolTheme.Background; StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=false; MinimizeBox=true; ShowInTaskbar=false;
            KeyPreview=true;KeyDown+=delegate(object sender,KeyEventArgs e) {if(e.KeyCode==Keys.Escape){Close();e.Handled=true;}};

            var header=new Panel { Dock=DockStyle.Top, Height=98, BackColor=ToolTheme.Ink };
            var brand=ToolTheme.Label("HiCAD  /  DRAWING TOOLS",9,true);brand.ForeColor=Color.FromArgb(126,219,220);brand.Location=new Point(24,16);
            var title=ToolTheme.Label("Open Seperate Drawing",19,true);title.ForeColor=Color.White;title.Location=new Point(22,39);
            header.Controls.Add(brand);header.Controls.Add(title);Controls.Add(header);

            var card=new Panel { Location=new Point(20,116),Size=new Size(510,140),BackColor=Color.White,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right };
            var cap=ToolTheme.Label("SINGLEPART FOLDER",9,true);cap.Location=new Point(16,14);
            pathBox=new TextBox { Location=new Point(16,42), Size=new Size(478,47),Multiline=true,ReadOnly=true,
                BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=ToolTheme.Ink,WordWrap=true,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right,AccessibleName="Saved Singlepart folder" };
            change=new ToolButton("Change Folder",false) { Location=new Point(16,94),Size=new Size(144,34) };
            change.Click+=delegate { ChooseFolder(); };
            var saved=ToolTheme.Label("Saved for your Windows account",8.5f,false);saved.ForeColor=ToolTheme.Muted;saved.Location=new Point(175,103);
            card.Controls.Add(cap);card.Controls.Add(pathBox);card.Controls.Add(change);card.Controls.Add(saved);Controls.Add(card);

            statusTitle=ToolTheme.Label("Ready to open",10,true);statusTitle.Location=new Point(24,273);
            statusText=ToolTheme.Label("Select one part in HiCAD, then click Open Selected.",9,false);
            statusText.AutoSize=false;statusText.Location=new Point(24,298);statusText.Size=new Size(500,36);statusText.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
            statusText.ForeColor=ToolTheme.Muted;Controls.Add(statusTitle);Controls.Add(statusText);

            open=new ToolButton("Open Selected",true) { Location=new Point(326,343),Size=new Size(204,38),Anchor=AnchorStyles.Bottom|AnchorStyles.Right };
            open.Click+=delegate { if(OpenRequested!=null)OpenRequested(this,EventArgs.Empty); };
            var note=ToolTheme.Label("SZA model  /  Existing files only",8.5f,false);note.ForeColor=ToolTheme.Muted;note.Location=new Point(24,355);note.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
            Controls.Add(open);Controls.Add(note);AcceptButton=open;
            try { Folder=settings.Load(); RefreshFolder(); }
            catch(Exception) { Folder=String.Empty;RefreshFolder();SetStatus("Choose your folder", "Saved settings could not be read. Use Change Folder to save them again.",true); }
        }
        public void RefreshFolder()
        {
            pathBox.Text=String.IsNullOrEmpty(Folder)?"No folder selected yet.":Folder;
            if(String.IsNullOrEmpty(Folder))SetStatus("First-time setup", "Click Change Folder once. Your selection will be remembered.",false);
            else if(!Directory.Exists(Folder))SetStatus("Folder unavailable", "Reconnect the folder or choose another location with Change Folder.",true);
        }
        public bool ChooseFolder()
        {
            if(Busy)return false;
            using(var browser=new FolderBrowserDialog())
            {
                browser.Description="Select the Singlepart folder containing your SZA models.";
                browser.ShowNewFolderButton=false;
                if(!String.IsNullOrEmpty(Folder)&&Directory.Exists(Folder))browser.SelectedPath=Folder;
                if(browser.ShowDialog(this)!=DialogResult.OK)return false;
                try { Folder=settings.Save(browser.SelectedPath);RefreshFolder();SetStatus("Folder saved", "Ready. Select a part and click Open Selected.",false);return true; }
                catch(Exception e) { SetStatus("Folder was not saved",e.Message,true);return false; }
            }
        }
        public void SetBusy(bool busy) { Busy=busy;open.Enabled=!busy;change.Enabled=!busy; }
        public void SetStatus(string title,string detail,bool error)
        {
            if(IsDisposed)return;
            statusTitle.Text=title;statusTitle.ForeColor=error?Color.FromArgb(160,55,41):ToolTheme.Accent;
            statusText.Text=detail;
        }
        public string ChooseFile(List<string> files)
        {
            using(var form=new Form())
            using(var list=new ListBox())
            {
                form.Text="Choose Matching Drawing";form.ClientSize=new Size(620,330);form.Font=Font;
                form.StartPosition=FormStartPosition.CenterParent;form.BackColor=ToolTheme.Background;form.MinimizeBox=false;form.MaximizeBox=false;
                var title=ToolTheme.Label("More than one model matches",15,true);title.Location=new Point(20,18);
                list.Location=new Point(20,60);list.Size=new Size(580,200);list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;
                foreach(var file in files)list.Items.Add(Path.GetFileName(file));list.SelectedIndex=0;
                var ok=new ToolButton("Open Drawing",true) {Location=new Point(432,278),Size=new Size(168,36),DialogResult=DialogResult.OK};
                var cancel=new ToolButton("Cancel",false) {Location=new Point(300,278),Size=new Size(120,36),DialogResult=DialogResult.Cancel};
                form.Controls.Add(title);form.Controls.Add(list);form.Controls.Add(ok);form.Controls.Add(cancel);form.AcceptButton=ok;form.CancelButton=cancel;
                list.DoubleClick+=delegate {if(list.SelectedIndex>=0){form.DialogResult=DialogResult.OK;form.Close();}};
                return form.ShowDialog(this)==DialogResult.OK&&list.SelectedIndex>=0?files[list.SelectedIndex]:null;
            }
        }
    }
}
