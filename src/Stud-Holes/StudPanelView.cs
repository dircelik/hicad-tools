using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace StudHolesModern
{
    // Reparents the ORIGINAL native controls: their click handlers and enabled states stay intact.
    public sealed class StudPanelView : UserControl
    {
        private static readonly Color Ink=Color.FromArgb(21,45,60), Accent=Color.FromArgb(0,125,139),
            Muted=Color.FromArgb(92,112,125), Background=Color.FromArgb(242,246,248), Line=Color.FromArgb(216,226,232);
        private readonly Label counter, heading, detail, sourceStatus;

        public StudPanelView(Label status,Button start,Button run,Button cancel)
        {
            sourceStatus=status; Dock=DockStyle.Fill; BackColor=Background; Font=new Font("Segoe UI",10);
            var banner=new Panel {Dock=DockStyle.Top,Height=98,BackColor=Ink};
            banner.Controls.Add(TextLabel("HiCAD  /  MANUFACTURING TOOLS",9,true,24,15,Color.FromArgb(126,219,220)));
            banner.Controls.Add(TextLabel("Stud Holes",23,true,22,37,Color.White));Controls.Add(banner);

            var specs=new Panel {Location=new Point(20,116),Size=new Size(550,78),BackColor=Color.White,Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right};
            specs.Controls.Add(TextLabel("HOLE DIAMETER",8.5f,true,16,10,Muted));
            specs.Controls.Add(TextLabel("\u00d8 1 mm",17,true,14,32,Ink));
            var divider=new Panel {Location=new Point(174,15),Size=new Size(1,48),BackColor=Line};specs.Controls.Add(divider);
            specs.Controls.Add(TextLabel("DRILLING DEPTH",8.5f,true,194,10,Muted));
            specs.Controls.Add(TextLabel("Next exit surface",14,true,192,35,Ink));Controls.Add(specs);

            var progress=new Panel {Location=new Point(20,208),Size=new Size(550,114),BackColor=Color.White,Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right};
            counter=TextLabel("0",31,true,14,10,Accent);counter.AutoSize=false;counter.Size=new Size(106,56);counter.TextAlign=ContentAlignment.MiddleCenter;
            progress.Controls.Add(counter);var caption=TextLabel("SELECTED PARTS",8,true,14,78,Muted);progress.Controls.Add(caption);
            heading=TextLabel("Ready to select",12,true,141,17,Ink);heading.AutoSize=false;heading.Size=new Size(390,26);heading.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
            detail=TextLabel("Click Start Selection, then Ctrl-click studs in HiCAD.",9,false,141,48,Muted);
            detail.AutoSize=false;detail.Size=new Size(390,54);detail.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
            progress.Controls.Add(heading);progress.Controls.Add(detail);Controls.Add(progress);

            var steps=TextLabel("1  START SELECTION     2  CTRL-CLICK STUDS     3  RUN",8.5f,true,24,339,Muted);Controls.Add(steps);
            StyleButton(start,"Start Selection",new Rectangle(20,370,168,40),false);
            StyleButton(run,"Run / Middle Mouse",new Rectangle(198,370,202,40),true);
            StyleButton(cancel,"Cancel / Esc",new Rectangle(410,370,160,40),false);
            Controls.Add(start);Controls.Add(run);Controls.Add(cancel);
            var footer=TextLabel("The selected studs stay in place. Holes are created in the contacting plate.",8.5f,false,24,423,Muted);
            Controls.Add(footer);

            sourceStatus.Visible=false;Controls.Add(sourceStatus);
            sourceStatus.TextChanged+=OnStatusChanged;SynchronizeStatus();
        }
        private static Label TextLabel(string text,float size,bool bold,int x,int y,Color color)
        {
            return new Label {Text=text,AutoSize=true,Location=new Point(x,y),ForeColor=color,BackColor=Color.Transparent,
                Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        }
        private static void StyleButton(Button button,string text,Rectangle bounds,bool primary)
        {
            button.Text=text;button.AccessibleName=text;button.SetBounds(bounds.X,bounds.Y,bounds.Width,bounds.Height);
            button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=primary?0:1;button.FlatAppearance.BorderColor=Line;
            button.UseVisualStyleBackColor=false;button.BackColor=primary?Accent:Color.White;button.ForeColor=primary?Color.White:Ink;
            button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(0,105,120):Color.FromArgb(228,238,242);
            button.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(0,91,105):Line;
            button.Font=new Font("Segoe UI",9.5f,FontStyle.Bold);button.Cursor=Cursors.Hand;button.Anchor=AnchorStyles.Left|AnchorStyles.Top;
        }
        private void OnStatusChanged(object sender,EventArgs e) {SynchronizeStatus();}
        private void SynchronizeStatus()
        {
            string text=sourceStatus.Text??String.Empty;
            Match count=Regex.Match(text,@"Selected parts:\s*(\d+)",RegexOptions.IgnoreCase);
            if(count.Success)counter.Text=count.Groups[1].Value;
            if(text.StartsWith("Ready.",StringComparison.OrdinalIgnoreCase))
            {counter.Text="0";heading.Text="Ready to select";detail.Text="Click Start Selection, then Ctrl-click studs in HiCAD.";heading.ForeColor=Ink;}
            else if(text.StartsWith("Selection active.",StringComparison.OrdinalIgnoreCase))
            {heading.Text="Selection active";detail.Text="Ctrl-click to add or remove studs. Middle mouse or Run starts drilling.";heading.ForeColor=Accent;}
            else if(text.StartsWith("Activating",StringComparison.OrdinalIgnoreCase))
            {counter.Text="0";heading.Text="Starting selection";detail.Text="Preparing HiCAD for a new selection batch.";heading.ForeColor=Accent;}
            else if(text.StartsWith("Reading selected",StringComparison.OrdinalIgnoreCase))
            {heading.Text="Processing selection";detail.Text="Reading the selected studs and their contacting plates.";heading.ForeColor=Accent;}
            else if(text.StartsWith("Finished.",StringComparison.OrdinalIgnoreCase))
            {heading.Text="Batch finished";detail.Text="Review the result report. Start Selection begins another batch.";heading.ForeColor=Accent;}
            else
            {heading.Text="Selection needs attention";detail.Text=text;heading.ForeColor=Color.FromArgb(160,75,28);}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)sourceStatus.TextChanged-=OnStatusChanged;
            base.Dispose(disposing);
        }
        public static void Apply(Form form)
        {
            if(form.Tag is StudPanelView)return;
            Button start=null,run=null,cancel=null;Label status=null;
            foreach(Control control in form.Controls)
            {
                var button=control as Button;
                if(button!=null)
                {
                    if(button.Text.StartsWith("Start",StringComparison.OrdinalIgnoreCase))start=button;
                    else if(button.Text.StartsWith("Run",StringComparison.OrdinalIgnoreCase))run=button;
                    else if(button.Text.StartsWith("Cancel",StringComparison.OrdinalIgnoreCase))cancel=button;
                }
                var label=control as Label;
                if(label!=null&&label.Text.StartsWith("Ready.",StringComparison.OrdinalIgnoreCase))status=label;
            }
            if(start==null||run==null||cancel==null||status==null)
                throw new InvalidOperationException("The installed Stud Holes panel is not compatible with this theme.");
            form.SuspendLayout();
            try
            {
                // Keep the same form, status label, buttons, timer, selection flow and native hooks.
                var view=new StudPanelView(status,start,run,cancel);
                form.Controls.Clear();form.Controls.Add(view);form.Tag=view;
                form.Text="Stud Holes";form.Font=new Font("Segoe UI",10);form.BackColor=Background;
                form.ClientSize=new Size(590,458);
            }
            finally {form.ResumeLayout(true);}
        }
    }
}
