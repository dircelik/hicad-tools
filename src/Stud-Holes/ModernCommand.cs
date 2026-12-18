using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using ISD.Scripting;
using ISD.CAD.Contexts;
using ISD.CAD.Data;
using ISD.CAD.Interface;

namespace StudHolesModern
{
    public class Script : ScriptBase
    {
        [ISD.Scripting.Context(typeof(UnconstrainedContext))]
        public static void Main()
        {
            var context=BaseContext as UnconstrainedContext;
            if(context==null)throw new Exception("Run Stud Holes inside HiCAD.");
            SystemCallbacks.Call(delegate
            {
                InitContext(context);
                try
                {
                    foreach(Form open in Application.OpenForms)
                    {
                        if(open.Name=="StudHoleControlPanel")
                        {
                            // An older active panel may be selecting: leave its controls and hooks alone.
                            open.Show();open.BringToFront();return;
                        }
                    }
                    var run=typeof(StudHolesRibbon.Script).GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic,null,
                        new Type[]{typeof(UnconstrainedContext),typeof(Scene),typeof(List<Node>)},null);
                    if(run==null)throw new Exception("The installed Stud Holes engine is not compatible with this panel.");
                    var panel=new StudHolesRibbon.StudSelectionPanel(context,delegate(Scene scene,List<Node> selected)
                    {
                        try {run.Invoke(null,new object[]{context,scene,selected});}
                        catch(TargetInvocationException e) {throw e.InnerException??e;}
                    });
                    try {StudPanelView.Apply(panel);panel.Show();}
                    catch {panel.Dispose();throw;}
                }
                catch(Exception e) {MessageBox.Show(e.Message,"Stud Holes",MessageBoxButtons.OK,MessageBoxIcon.Error);}
                finally {DisposeContext();}
            });
        }
    }
}
