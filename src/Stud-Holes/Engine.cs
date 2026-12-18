namespace StudHolesRibbon {
// HiCAD 2026 API 31.2.2: use the control panel and Ctrl-selection, then middle-click to create diameter 1 mm bores.
// Depth: Next exit surface (ExitSurface), not Through or blind depth.
using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ISD.Scripting;
using ISD.BaseTypes;
using ISD.Math;
using ISD.CAD.Base;
using ISD.CAD.Data;
using ISD.CAD.Contexts;
using ISD.CAD.Interface;
using ISD.CAD.Creators;
using ISD.CAD.StdProcessing;
using CoreCylinder=ISD.Core.API.Cylinder;
using CoreFace=ISD.Core.API.Face;

public class Script : ScriptBase
{
    [ISD.Scripting.Context(typeof(UnconstrainedContext))]
    public static void Main()
    {
        UnconstrainedContext context=BaseContext as UnconstrainedContext;
        if(context==null)throw new Exception("HiCAD context missing.");
        SystemCallbacks.Call(delegate
        {
            InitContext(context);
            try
            {
                foreach(Form open in Application.OpenForms)
                    if(open.Name=="StudHoleControlPanel") { open.Show();open.BringToFront();return; }
                var panel=new StudSelectionPanel(context,delegate(Scene scene,List<Node> selected)
                { Run(context,scene,selected); });
                panel.Show();
            }
            catch(Exception e) { MessageBox.Show(e.ToString(),"Stud holes: error"); }
            finally { DisposeContext(); }
        });
    }
    private static void Run(UnconstrainedContext context,Scene scene,List<Node> selectedNodes)
    {
        context.CheckPermission(ContextPermissions.ModifyNode);
        if(scene==null || !scene.Valid || !scene.Active)throw new Exception("The source drawing is no longer active.");
        var studs=new List<Part>();
        var excluded=new HashSet<string>();
        var selectedIds=new HashSet<string>();
        foreach(Node selected in selectedNodes)
        {
            Part part=selected as Part;
            if(part==null || !part.Exists || !selectedIds.Add(part.UID))continue;
            studs.Add(part);
            foreach(Node child in part.NodeTree)excluded.Add(child.UID);
            excluded.Add(part.UID);
        }
        if(studs.Count==0)return;
        CoordinateSystem previous=scene.ActiveCoorSys;
        int made=0;
        var report=new StringBuilder();
        try
        {
            if(!scene.Active)throw new Exception("The active drawing changed during selection.");
            scene.ActiveCoorSys=CoordinateSystem.Global();
            var faces=ReadPlateFaces(scene,excluded,report);
            if(faces.Count==0)throw new Exception("No planar faces found on native sheet/plate parts. Expected: SheetMetal, SteelPlate or ElongatedPlate.");
            var plans=new List<HolePlan>();
            foreach(Part stud in studs)
            {
                try
                {
                    StudData data=ReadStud(stud);
                    HolePlan plan=HolePlanner.Find(data,faces);
                    bool duplicate=false;
                    foreach(HolePlan known in plans)
                        if(known.Face.PartId==plan.Face.PartId && (known.Point-plan.Point).Length<1e-4)duplicate=true;
                    if(duplicate)report.AppendLine(Label(stud)+": duplicate position in the selection; skipped.");
                    else plans.Add(plan);
                }
                catch(Exception e) { report.AppendLine(Label(stud)+": "+e.Message); }
            }
            if(plans.Count==0)
            {
                MessageBox.Show(report.ToString(),"No holes proposed");
                return;
            }
            // Run/middle-click is the explicit creation action requested by the user.
            List<HolePlan> accepted=plans;
            using(Undo.GetMultiStepUndoGuard())
            {
                foreach(HolePlan hole in accepted)
                {
                    Part plate=hole.Face.Target as Part;
                    if(plate==null || !plate.Exists || plate.IsLocked || plate.IsLockedAgainstProcessing)
                        throw new Exception("Target plate is unavailable or locked: "+hole.Face.PartName);
                    V3 x,y;HolePlanner.Basis(hole.Normal,out x,out y);
                    var cs=new CoordinateSystem(P(hole.Point),N(x),N(y),N(hole.Normal));
                    var bore=new Bore(new Diameter(1.0));
                    bore.DepthMode=Bore.DrillingDepthMode.ExitSurface;
                    var position=AbsolutePointCreator.CreatePoint(new Point3D(0,0,0));
                    var operation=new StandardProcessing2(cs,bore,position);
                    operation.EntryMode=EntryMode.ProcessingPlane;
                    operation.ReverseProcessingDirection=false;
                    if(!operation.Valid)throw new Exception("Invalid hole parameters.");
                    plate.Apply(operation);
                    made++;
                    report.AppendLine("CREATED: "+hole.Stud.Name+" -> "+hole.Face.PartName+" / "+Format(hole.Point)+" / Feature "+operation.FeatID);
                }
            }
            context.EnforceBrowserUpdate();context.EnforceRedraw();
            MessageBox.Show(made+" hole(s) created.\nDiameter: 1 mm\nDepth: Next exit surface\n\n"+report,
                            "Stud holes");
        }
        catch(Exception e)
        {
            context.EnforceBrowserUpdate();context.EnforceRedraw();
            MessageBox.Show("Created before the error: "+made+" hole(s).\n"+e+"\n\n"+report,"Stud holes: stopped");
        }
        finally
        {
            if(scene.Valid)scene.ActiveCoorSys=previous;
            try
            {
                string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HiCADTools","StudHoles");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"last-run.txt"),DateTime.Now.ToString("s")+"\nCreated: "+made+"\n"+report);
            }
            catch { /* Geometry result must not be hidden by an optional log failure. */ }
        }
    }
    private static StudData ReadStud(Part stud)
    {
        var axes=new List<AxisGroup>();
        FacetEnumerator facets=stud.FacetEnumerator;facets.IncludeFacetsOfChildren=true;
        foreach(Facet f in facets)
        {
            CoreCylinder cylinder=f.TopoFace.Surface as CoreCylinder;
            if(cylinder==null)continue;
            V3 point=V(cylinder.PointOnAxis),direction=V(cylinder.AxisDir).Unit();
            double area=f.GetSurfaceArea();
            AxisGroup group=null;
            foreach(AxisGroup known in axes)
                if(Math.Abs(V3.Dot(known.Direction,direction))>0.99985 &&
                   V3.Cross(point-known.Point,known.Direction).Length<0.05) { group=known;break; }
            if(group==null) { group=new AxisGroup {Point=point,Direction=direction};axes.Add(group); }
            group.Area+=area;
        }
        if(axes.Count==0)throw new Exception("No analytic cylinder axis detected. No origin or estimated axis was used.");
        axes.Sort(delegate(AxisGroup a,AxisGroup b) {return b.Area.CompareTo(a.Area);});
        if(axes.Count>1 && axes[1].Area>axes[0].Area*0.15)
            throw new Exception("Several non-coaxial cylinders detected. Select one stud rather than an assembly.");
        AxisGroup axis=axes[0];
        V3 x,y;HolePlanner.Basis(axis.Direction,out x,out y);
        var cs=new CoordinateSystem(P(axis.Point),N(x),N(y),N(axis.Direction));
        Box3D box=stud.GetBoundingBox(cs,true,BoundingBoxCalculationMode.Solids);
        if(!box.IsValid || box.SizeZ<=0)throw new Exception("Could not determine the stud length.");
        return new StudData {Id=stud.UID,Name=Label(stud),AxisPoint=axis.Point,Axis=axis.Direction,
                             Min=box.Location.Z,Max=box.Location.Z+box.SizeZ};
    }
    private static List<FaceData> ReadPlateFaces(Scene scene,HashSet<string> excluded,StringBuilder report)
    {
        var result=new List<FaceData>();var visited=new HashSet<string>();
        foreach(Node node in scene.Nodes)
        {
            if(node.Type!=NodeType.SheetMetal && node.Type!=NodeType.SteelPlate && node.Type!=NodeType.ElongatedPlate)continue;
            Part root=node as Part;
            if(root==null || excluded.Contains(root.UID))continue;
            FacetEnumerator facets=root.FacetEnumerator;facets.IncludeFacetsOfChildren=true;
            foreach(Facet f in facets)
            {
                if(!f.Planar || !visited.Add(f.UID))continue;
                Part owner=f.Part;
                if(owner==null || excluded.Contains(owner.UID) || owner.IsStandardPart || owner.IsLocked || owner.IsReduced)continue;
                CoreFace face=f.TopoFace;
                result.Add(new FaceData {PartId=owner.UID,PartName=Label(owner),Target=owner,
                    Point=V(f.CenterOfGravity),Normal=V(f.Normal),
                    Contains=delegate(V3 p) {return face.Contains(P(p),0.0001);} });
            }
        }
        report.AppendLine("Candidate plate faces: "+result.Count);
        return result;
    }
    private class AxisGroup {public V3 Point,Direction;public double Area;}
    private static string Label(Node n) {return string.IsNullOrEmpty(n.Name)?n.UID:n.Name;}
    private static V3 V(Point3D p) {return new V3(p.X,p.Y,p.Z);}
    private static V3 V(NormVector3D p) {return new V3(p.X,p.Y,p.Z);}
    private static Point3D P(V3 p) {return new Point3D(p.X,p.Y,p.Z);}
    private static NormVector3D N(V3 p) {return new NormVector3D(p.X,p.Y,p.Z);}
    public static string Format(V3 p) {return string.Format(CultureInfo.InvariantCulture,"{0:F3}; {1:F3}; {2:F3}",p.X,p.Y,p.Z);}
}
// CONTROL PANEL: leaves HiCAD in ordinary selection mode for native Ctrl-click.
public sealed class StudSelectionPanel : Form
{
    private readonly UnconstrainedContext Context;
    private readonly Action<Scene,List<Node>> ExecuteHoles;
    private Scene SourceScene;
    private readonly StudSelectionFlow Flow=new StudSelectionFlow();
    private readonly System.Windows.Forms.Timer Poll=new System.Windows.Forms.Timer();
    private readonly Label Status=new Label();
    private readonly Button StartButton=new Button();
    private readonly Button RunButton=new Button();
    private readonly Button CancelSelectionButton=new Button();
    private bool RefreshQueued, Starting, ClosingPanel;
    private IntPtr MouseHandle,KeyboardHandle;
    private HookProc MouseObserver,KeyboardObserver;
    private delegate IntPtr HookProc(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)]
    private static extern IntPtr SetWindowsHookEx(int kind,HookProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr handle,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    public StudSelectionPanel(UnconstrainedContext context,Action<Scene,List<Node>> execute)
    {
        Context=context;ExecuteHoles=execute;
        Name="StudHoleControlPanel";
        Text="Stud holes | Diameter 1 mm";
        Width=560;Height=230;FormBorderStyle=FormBorderStyle.FixedToolWindow;
        MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.CenterScreen;
        var instructions=new Label {Left=12,Top=12,Width=520,Height=48,
            Text="Click Start selection, then Ctrl-click the studs in HiCAD.\nMiddle mouse = Run | Esc = Cancel | Depth: Next exit surface"};
        Status.SetBounds(12,68,520,42);Status.Text="Ready. Click Start selection.";
        StartButton.SetBounds(12,120,155,34);StartButton.Text="Start selection";
        RunButton.SetBounds(177,120,185,34);RunButton.Text="Run (middle mouse)";RunButton.Enabled=false;
        CancelSelectionButton.SetBounds(372,120,155,34);CancelSelectionButton.Text="Cancel (Esc)";
        StartButton.Click+=delegate { QueueStart(); };
        RunButton.Click+=delegate { Flow.RequestRun(); };
        CancelSelectionButton.Click+=delegate { if(Flow.Cancel())Close(); };
        Controls.Add(instructions);Controls.Add(Status);Controls.Add(StartButton);Controls.Add(RunButton);Controls.Add(CancelSelectionButton);
        FormClosing+=delegate(object sender,FormClosingEventArgs e)
        {
            if(Flow.Phase==StudSelectionPhase.Executing) { e.Cancel=true;return; }
            Flow.Cancel();Cleanup();
        };
        FormClosed+=delegate { Cleanup(); };
        Poll.Interval=120;Poll.Tick+=OnTick;Poll.Start();
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    private void WithContext(Action action)
    {
        ScriptBase.InitContext(Context);
        try { action(); }
        finally { ScriptBase.DisposeContext(); }
    }
    private void QueueStart()
    {
        if(Starting || IsDisposed || Flow.IsSelecting)return;
        Starting=true;StartButton.Enabled=false;Status.Text="Activating selection...";
        SystemCallbacks.Call(delegate
        {
            if(IsDisposed || ClosingPanel || Flow.Phase==StudSelectionPhase.Cancelled)return;
            try
            {
                WithContext(delegate
                {
                    Context.CheckPermission(ContextPermissions.ModifyNode);
                    if(Selection.IsSelecting)throw new Exception("Finish the current HiCAD command before starting selection.");
                    SourceScene=Context.ActiveScene;
                    if(SourceScene==null || !SourceScene.Valid || !SourceScene.Active)throw new Exception("No active drawing.");
                    // Start a fresh batch, then leave all Ctrl-click processing to HiCAD.
                    SourceScene.SelectedNodes=new List<Node>();
                    InstallHooks();Flow.Begin();
                    RunButton.Enabled=true;Status.Text="Selection active. Ctrl-click studs. Selected parts: 0";
                });
            }
            catch(Exception error) { RemoveHooks();Flow.Finish();StartButton.Enabled=true;Status.Text=error.Message; }
            finally { Starting=false; }
        });
    }
    private void OnTick(object sender,EventArgs e)
    {
        if(IsDisposed || ClosingPanel)return;
        if(Flow.Phase==StudSelectionPhase.Cancelled) { Close();return; }
        if(Flow.TryQueue())
        {
            RunButton.Enabled=false;Status.Text="Reading selected studs...";
            SystemCallbacks.Call(RunSelection);
            return;
        }
        if(!Flow.IsSelecting || RefreshQueued)return;
        RefreshQueued=true;
        SystemCallbacks.Call(delegate
        {
            try
            {
                if(IsDisposed || ClosingPanel || !Flow.IsSelecting)return;
                WithContext(delegate
                {
                    if(!SourceScene.Valid || !SourceScene.Active) { Flow.Cancel();return; }
                    int count=0;
                    foreach(Node node in SourceScene.SelectedNodes)if(node is Part)count++;
                    Status.Text="Selection active. Ctrl-click studs. Selected parts: "+count;
                });
            }
            catch { Flow.Cancel(); }
            finally { RefreshQueued=false; }
        });
    }
    private void RunSelection()
    {
        if(IsDisposed || ClosingPanel || Flow.Phase!=StudSelectionPhase.Queued)return;
        bool executing=false;
        try
        {
            WithContext(delegate
            {
                if(!SourceScene.Valid || !SourceScene.Active)throw new Exception("The source drawing changed. Start selection again.");
                // Snapshot the CURRENT Ctrl-selection, including any Ctrl-deselections.
                var selected=new List<Node>(SourceScene.SelectedNodes);
                bool hasPart=false;
                foreach(Node node in selected)if(node is Part) { hasPart=true;break; }
                if(!hasPart)
                {
                    Flow.NoSelection();RunButton.Enabled=true;
                    Status.Text="No parts selected. Ctrl-click at least one stud, then middle-click.";
                    return;
                }
                if(!Flow.TryExecute())return; // Esc wins until processing actually starts.
                executing=true;RemoveHooks();Hide();
                ExecuteHoles(SourceScene,selected);
            });
        }
        catch(Exception error) { MessageBox.Show(error.ToString(),"Stud holes: error"); }
        finally
        {
            if(executing)
            {
                Flow.Finish();StartButton.Enabled=true;RunButton.Enabled=false;
                Status.Text="Finished. Click Start selection for another batch.";
                if(!IsDisposed)Show();
            }
            else if(Flow.Phase==StudSelectionPhase.Queued)
            {
                RemoveHooks();Flow.Finish();StartButton.Enabled=true;
                Status.Text="Selection stopped. Click Start selection to try again.";
            }
        }
    }
    private void InstallHooks()
    {
        RemoveHooks();
        MouseObserver=MouseHook;KeyboardObserver=KeyboardHook;
        uint thread=GetCurrentThreadId();
        try
        {
            MouseHandle=SetWindowsHookEx(7,MouseObserver,IntPtr.Zero,thread); // WH_MOUSE, this HiCAD UI thread
            if(MouseHandle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"Could not enable the middle mouse Run action.");
            KeyboardHandle=SetWindowsHookEx(2,KeyboardObserver,IntPtr.Zero,thread); // WH_KEYBOARD, same thread
            if(KeyboardHandle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"Could not enable Esc cancellation.");
        }
        catch { RemoveHooks();throw; }
    }
    private IntPtr MouseHook(int code,IntPtr message,IntPtr data)
    {
        try
        {
            // Wait for middle-button release before queuing work, and suppress both
            // messages so HiCAD does not clear/change the current selection first.
            if(code==0 && Flow.Mouse(message.ToInt32()))return new IntPtr(1);
        }
        catch { Flow.Cancel(); }
        return CallNextHookEx(MouseHandle,code,message,data);
    }
    private IntPtr KeyboardHook(int code,IntPtr key,IntPtr flags)
    {
        try
        {
            if(code>=0 && key.ToInt32()==27)
            {
                if(Flow.Cancel())return new IntPtr(1);
            }
        }
        catch { Flow.Cancel(); }
        // Ctrl and every other key remain entirely native to HiCAD.
        return CallNextHookEx(KeyboardHandle,code,key,flags);
    }
    private void RemoveHooks()
    {
        if(MouseHandle!=IntPtr.Zero) { UnhookWindowsHookEx(MouseHandle);MouseHandle=IntPtr.Zero; }
        if(KeyboardHandle!=IntPtr.Zero) { UnhookWindowsHookEx(KeyboardHandle);KeyboardHandle=IntPtr.Zero; }
        GC.KeepAlive(MouseObserver);GC.KeepAlive(KeyboardObserver);
    }
    private void Cleanup()
    {
        if(ClosingPanel)return;
        ClosingPanel=true;Poll.Stop();Poll.Tick-=OnTick;Poll.Dispose();RemoveHooks();
    }
}

// SELECTION FLOW
public enum StudSelectionPhase { Idle, Selecting, MiddlePressed, Ready, Queued, Executing, Cancelled }
public sealed class StudSelectionFlow
{
    public StudSelectionPhase Phase { get; private set; }
    public bool IsSelecting { get { return Phase==StudSelectionPhase.Selecting || Phase==StudSelectionPhase.MiddlePressed; } }
    public void Begin() { Phase=StudSelectionPhase.Selecting; }
    public bool Mouse(int message)
    {
        if((message==0x0207 || message==0x0209) && IsSelecting) { Phase=StudSelectionPhase.MiddlePressed;return true; }
        if(message==0x0208 && Phase==StudSelectionPhase.MiddlePressed) { Phase=StudSelectionPhase.Ready;return true; }
        if((message==0x0207 || message==0x0208 || message==0x0209) &&
           (Phase==StudSelectionPhase.Ready || Phase==StudSelectionPhase.Queued))return true;
        return false;
    }
    public void RequestRun() { if(IsSelecting)Phase=StudSelectionPhase.Ready; }
    public bool TryQueue()
    {
        if(Phase!=StudSelectionPhase.Ready)return false;
        Phase=StudSelectionPhase.Queued;return true;
    }
    public bool TryExecute()
    {
        if(Phase!=StudSelectionPhase.Queued)return false;
        Phase=StudSelectionPhase.Executing;return true;
    }
    public void NoSelection() { if(Phase==StudSelectionPhase.Queued)Phase=StudSelectionPhase.Selecting; }
    public bool Cancel()
    {
        if(Phase==StudSelectionPhase.Executing)return false;
        Phase=StudSelectionPhase.Cancelled;return true;
    }
    public void Finish() { Phase=StudSelectionPhase.Idle; }
}

// GEOMETRY CORE

public struct V3
{
    public double X, Y, Z;
    public V3(double x,double y,double z) { X=x;Y=y;Z=z; }
    public static V3 operator +(V3 a,V3 b) { return new V3(a.X+b.X,a.Y+b.Y,a.Z+b.Z); }
    public static V3 operator -(V3 a,V3 b) { return new V3(a.X-b.X,a.Y-b.Y,a.Z-b.Z); }
    public static V3 operator *(V3 a,double s) { return new V3(a.X*s,a.Y*s,a.Z*s); }
    public static double Dot(V3 a,V3 b) { return a.X*b.X+a.Y*b.Y+a.Z*b.Z; }
    public static V3 Cross(V3 a,V3 b) { return new V3(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X); }
    public double Length { get { return Math.Sqrt(Dot(this,this)); } }
    public V3 Unit() { double l=Length; if(l<1e-12)throw new Exception("Zero direction.");return this*(1/l); }
}
public class StudData
{
    public string Id, Name;
    public V3 AxisPoint, Axis;
    public double Min,Max;
}
public class FaceData
{
    public string PartId, PartName;
    public V3 Point, Normal;
    public Func<V3,bool> Contains;
    public object Target;
}
public class HolePlan
{
    public StudData Stud;
    public FaceData Face;
    public V3 Point, Normal;
    public double ContactGap, Thickness;
}
public static class HolePlanner
{
    public const double ContactTolerance=0.20;
    public const double EdgeRadius=0.52;
    public static void Basis(V3 normal,out V3 x,out V3 y)
    {
        V3 z=normal.Unit();
        V3 seed=Math.Abs(z.X)<0.85?new V3(1,0,0):new V3(0,1,0);
        x=V3.Cross(seed,z).Unit();y=V3.Cross(z,x).Unit();
    }
    private static bool CircleFits(FaceData face,V3 point)
    {
        if(!face.Contains(point))return false;
        V3 x,y;Basis(face.Normal,out x,out y);
        for(int i=0;i<8;i++)
        {
            double a=i*Math.PI/4;
            if(!face.Contains(point+x*(EdgeRadius*Math.Cos(a))+y*(EdgeRadius*Math.Sin(a))))return false;
        }
        return true;
    }
    public static HolePlan Find(StudData stud,List<FaceData> faces)
    {
        V3 axis=stud.Axis.Unit();
        var options=new List<HolePlan>();
        foreach(FaceData face in faces)
        {
            V3 normal=face.Normal.Unit();
            double denom=V3.Dot(axis,normal);
            if(Math.Abs(denom)<0.99985)continue; // within approximately one degree
            double t=V3.Dot(face.Point-stud.AxisPoint,normal)/denom;
            double gap=Math.Min(Math.Abs(t-stud.Min),Math.Abs(t-stud.Max));
            if(gap>ContactTolerance)continue;
            V3 point=stud.AxisPoint+axis*t;
            if(!CircleFits(face,point))continue;
            V3 center=stud.AxisPoint+axis*((stud.Min+stud.Max)*0.5);
            if(V3.Dot(center-point,normal)<0)normal=normal*(-1);
            // The processing plane faces the stud; drilling runs along -normal.
            double thickness=double.PositiveInfinity;
            foreach(FaceData exit in faces)
            {
                if(exit.PartId!=face.PartId || Math.Abs(V3.Dot(exit.Normal.Unit(),normal))<0.99985)continue;
                double d=V3.Dot(exit.Point-point,exit.Normal)/V3.Dot(normal*(-1),exit.Normal);
                if(d<=1e-4 || d>=thickness)continue;
                if(CircleFits(exit,point-normal*d))thickness=d;
            }
            if(double.IsInfinity(thickness))continue;
            bool repeated=false;
            foreach(HolePlan p in options)
                if(p.Face.PartId==face.PartId && (p.Point-point).Length<1e-4)repeated=true;
            if(!repeated)options.Add(new HolePlan { Stud=stud,Face=face,Point=point,Normal=normal,
                                                  ContactGap=gap,Thickness=thickness });
        }
        if(options.Count==0)throw new Exception("No clear contact face. Check the plate type, stud contact or an existing hole.");
        options.Sort(delegate(HolePlan a,HolePlan b) { return a.ContactGap.CompareTo(b.ContactGap); });
        if(options.Count>1 && options[1].ContactGap-options[0].ContactGap<0.05)
            throw new Exception("Several plate faces match. No automatic hole was proposed.");
        return options[0];
    }
}
}
