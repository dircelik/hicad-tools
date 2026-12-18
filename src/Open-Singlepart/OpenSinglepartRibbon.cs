using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Windows.Forms;
using ISD.Scripting;
using ISD.CAD.Data;
using ISD.CAD.Contexts;
using ISD.CAD.Interface;

namespace OpenSinglepartRibbonV3
{
    public class Script : ScriptBase
    {
        private static DrawingPanel panel;
        private const string PositionTextAttribute="$PTXT";

        [ISD.Scripting.Context(typeof(UnconstrainedContext))]
        public static void Main()
        {
            var context=BaseContext as UnconstrainedContext;
            if(context==null) {MessageBox.Show("Run this command inside HiCAD.","Open Seperate Drawing");return;}
            SystemCallbacks.Call(delegate
            {
                InitContext(context);
                try
                {
                    if(panel==null||panel.IsDisposed)
                    {
                        // Replace the prior version's modeless window after an in-session update.
                        var previousPanels=new List<Form>();
                        foreach(Form open in Application.OpenForms)
                            if(open.Name==DrawingPanel.PanelName&&open.GetType().Assembly!=typeof(DrawingPanel).Assembly)previousPanels.Add(open);
                        foreach(Form previous in previousPanels)previous.Close();
                        panel=new DrawingPanel(FolderSettings.ForCurrentUser());
                        var currentPanel=panel;
                        currentPanel.OpenRequested+=delegate { QueueOpen(context,currentPanel); };
                        IntPtr owner=Process.GetCurrentProcess().MainWindowHandle;
                        if(owner!=IntPtr.Zero)currentPanel.Show(new WindowOwner(owner));else currentPanel.Show();
                    }
                    else {panel.Show();panel.BringToFront();}
                    ExecuteOpen(context,panel);
                }
                catch(Exception error) {if(panel!=null&&!panel.IsDisposed)panel.SetStatus("Could not open drawing",error.Message,true);}
                finally {DisposeContext();}
            });
        }

        private static void QueueOpen(UnconstrainedContext context,DrawingPanel window)
        {
            if(window.IsDisposed||window.Busy)return;
            window.SetBusy(true);
            SystemCallbacks.Call(delegate
            {
                InitContext(context);
                try {if(!window.IsDisposed){window.SetBusy(false);ExecuteOpen(context,window);}}
                catch(Exception error) {if(!window.IsDisposed)window.SetStatus("Could not open drawing",error.Message,true);}
                finally {if(!window.IsDisposed)window.SetBusy(false);DisposeContext();}
            });
        }

        private static void ExecuteOpen(UnconstrainedContext context,DrawingPanel window)
        {
            if(window.IsDisposed||window.Busy)return;
            Scene sourceScene=context.ActiveScene;
            if(sourceScene==null||!sourceScene.Valid)
            {window.SetStatus("Open an assembly", "Open your HiCAD model, select one part, then click Open Selected.",false);return;}
            var selected=new List<Node>(sourceScene.SelectedNodes);
            if(selected.Count>1) {window.SetStatus("Select one part", "More than one part is selected. Keep one part selected and try again.",false);return;}
            Node part=selected.Count==1?selected[0]:sourceScene.ActiveNode;
            if(part==null||!part.Exists) {window.SetStatus("Select a part", "Select or activate one part in HiCAD, then click Open Selected.",false);return;}
            string uid=part.UID;
            int rawNumber=part.Properties.ItemNumber;
            string text=part.AttributeSet.GetValue<string>(PositionTextAttribute);
            if(rawNumber==0) {window.SetStatus("Position number missing", "Assign a position number to this part first.",false);return;}
            int number;
            try {number=SinglepartResolver.PositionNumberIdentity(rawNumber);}
            catch(ArgumentOutOfRangeException error) {window.SetStatus("Position number unavailable",error.Message,true);return;}
            if(String.IsNullOrWhiteSpace(text)) {window.SetStatus("Position text missing", "Fill in Positionstext for this part first.",false);return;}
            if(String.IsNullOrEmpty(window.Folder)) {if(!window.ChooseFolder())return;}
            if(!Directory.Exists(window.Folder))
            {window.SetStatus("Folder unavailable", "Reconnect the saved folder or use Change Folder to choose another one.",true);return;}
            window.SetBusy(true);
            try
            {
                window.SetStatus("Finding drawing", text+" / "+number.ToString(CultureInfo.InvariantCulture),false);
                List<string> matches=SinglepartResolver.FindMatches(Directory.GetFiles(window.Folder,"*"+number.ToString(CultureInfo.InvariantCulture)+".SZA",SearchOption.TopDirectoryOnly),text,number);
                if(matches.Count==0)
                {window.SetStatus("Drawing not found", "Expected: "+text+" "+number.ToString(CultureInfo.InvariantCulture)+".SZA. Check the saved folder or use Change Folder.",true);return;}
                string target=matches.Count==1?matches[0]:window.ChooseFile(matches);
                if(target==null) {window.SetStatus("Opening cancelled", "No drawing was opened.",false);return;}
                if(!sourceScene.Valid||!sourceScene.Active)throw new Exception("The source drawing changed. Select the part again.");
                Node current=sourceScene.NodeByUID(uid);
                if(current==null||!current.Exists||current.Properties.ItemNumber!=rawNumber||
                    current.AttributeSet.GetValue<string>(PositionTextAttribute)!=text)
                    throw new Exception("The source part or its position changed. Select the part again.");
                OpenTarget(context,target);
                window.SetStatus("Drawing opened",Path.GetFileName(target),false);
            }
            catch(Exception error) {window.SetStatus("Could not open drawing",error.Message,true);}
            finally {window.SetBusy(false);}
        }

        private static void OpenTarget(UnconstrainedContext context,string target)
        {
            if(!File.Exists(target))throw new FileNotFoundException("The SZA file is no longer available.");
            SceneSlot empty=null,previous=null;
            foreach(SceneSlot slot in context.SceneSlots)
            {
                if(slot.Active)previous=slot;
                if(slot.Empty) {if(empty==null)empty=slot;continue;}
                Scene scene=slot.Scene;
                if(scene!=null&&scene.Valid&&SinglepartResolver.SameFullPath(scene.Name,target)) {slot.Activate();return;}
            }
            if(empty==null)throw new Exception("No empty drawing slot is available. Close an unused drawing and try again.");
            if(previous==null)throw new Exception("Cannot identify the current drawing slot. No file was opened.");
            try
            {
                empty.Activate();
                if(!empty.Active)throw new Exception("HiCAD could not activate an empty drawing slot.");
                Scene opened=context.Load(target);
                if(opened==null||!opened.Valid)throw new Exception("HiCAD could not load a valid SZA drawing.");
            }
            catch {try {previous.Activate();}catch {}throw;}
        }
        private sealed class WindowOwner : IWin32Window
        {
            public IntPtr Handle {get;private set;}
            public WindowOwner(IntPtr handle) {Handle=handle;}
        }
    }
}
