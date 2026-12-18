using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SelectGeometricEqualsModern
{
    public sealed class ResultDialog : Form
    {
        private static readonly Color Ink=Color.FromArgb(21,45,60), Accent=Color.FromArgb(0,125,139),
            Muted=Color.FromArgb(92,112,125), Background=Color.FromArgb(242,246,248), Line=Color.FromArgb(216,226,232);

        public ResultDialog(int selected,int compared,double startupMs,double searchMs,double selectionMs)
        {
            Text="Select Geometric Equals";Name="GeometricEqualsResult";Font=new Font("Segoe UI",10);
            ClientSize=new Size(560,430);FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=false;MaximizeBox=false;ShowInTaskbar=false;TopMost=true;
            StartPosition=FormStartPosition.CenterParent;BackColor=Background;

            var header=new Panel {Dock=DockStyle.Top,Height=100,BackColor=Ink};
            header.Controls.Add(Label("HiCAD  /  SELECTION TOOLS",9,true,24,16,Color.FromArgb(126,219,220)));
            header.Controls.Add(Label("Select Geometric Equals",20,true,22,40,Color.White));Controls.Add(header);

            var counts=new Panel {Location=new Point(20,118),Size=new Size(520,110),BackColor=Color.White};
            counts.Controls.Add(Label(selected.ToString("N0",CultureInfo.CurrentCulture),31,true,16,8,Accent));
            counts.Controls.Add(Label("SELECTED PARTS",8.5f,true,18,77,Muted));
            counts.Controls.Add(new Panel {Location=new Point(253,18),Size=new Size(1,72),BackColor=Line});
            counts.Controls.Add(Label(compared.ToString("N0",CultureInfo.CurrentCulture),31,true,276,8,Ink));
            counts.Controls.Add(Label("OTHER PARTS COMPARED",8.5f,true,278,77,Muted));Controls.Add(counts);

            var heading=Label(selected>1?"Selection complete":"No additional matches",11,true,24,244,Accent);
            Controls.Add(heading);
            var explanation=Label(selected>1?"Identical parts are selected in HiCAD, including the source part.":
                "The source part remains selected. No additional identical parts were found.",9,false,24,272,Muted);
            explanation.AutoSize=false;explanation.Size=new Size(512,36);Controls.Add(explanation);

            var timing=new Panel {Location=new Point(20,316),Size=new Size(520,53),BackColor=Color.White};
            Timing(timing,"Startup",startupMs,16);Timing(timing,"Geometry search",searchMs,181);Timing(timing,"Apply selection",selectionMs,356);
            Controls.Add(timing);

            var note=Label("Closing this window keeps your selection.",8.5f,false,24,390,Muted);Controls.Add(note);
            var done=new Button {Text="Done",AccessibleName="Done",DialogResult=DialogResult.OK,Location=new Point(406,381),Size=new Size(134,34),
                Font=new Font("Segoe UI",10,FontStyle.Bold),FlatStyle=FlatStyle.Flat,BackColor=Accent,ForeColor=Color.White,UseVisualStyleBackColor=false,Cursor=Cursors.Hand};
            done.FlatAppearance.BorderSize=0;done.FlatAppearance.MouseOverBackColor=Color.FromArgb(0,105,120);
            Controls.Add(done);AcceptButton=done;CancelButton=done;
        }
        private static Label Label(string text,float size,bool bold,int x,int y,Color color)
        {
            return new Label {Text=text,Location=new Point(x,y),AutoSize=true,ForeColor=color,BackColor=Color.Transparent,
                Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        }
        private static void Timing(Panel panel,string title,double milliseconds,int x)
        {
            panel.Controls.Add(Label(title,8.5f,false,x,6,Muted));
            panel.Controls.Add(Label((milliseconds/1000.0).ToString("F2",CultureInfo.CurrentCulture)+" s",10,true,x,25,Ink));
        }
        public static void ShowResult(int selected,int compared,double startupMs,double searchMs,double selectionMs)
        {
            using(var form=new ResultDialog(selected,compared,startupMs,searchMs,selectionMs))
            {
                IntPtr owner=Process.GetCurrentProcess().MainWindowHandle;
                if(owner!=IntPtr.Zero)form.ShowDialog(new WindowOwner(owner));else form.ShowDialog();
            }
        }
        private sealed class WindowOwner : IWin32Window
        {
            public IntPtr Handle {get;private set;}
            public WindowOwner(IntPtr handle) {Handle=handle;}
        }
    }
}
