namespace SelectGeometricEqualsModern {
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using ISD.CAD.Data;
using ISD.CAD.Contexts;

// Run inside HiCAD, after activating one part.
public class Command : ISD.Scripting.ScriptBase
{
    public static UnconstrainedContext Context
    {
        get { return BaseContext as UnconstrainedContext; }
    }

    public static double StartupMilliseconds;
    [ISD.Scripting.Context(typeof(UnconstrainedContext))]
    public static void Main()
    {
        var context = Context;
        if (context == null || context.ActiveScene == null)
        {
            MessageBox.Show("Bitte zuerst eine Konstruktion oeffnen.", "Select Geometric Equals");
            return;
        }
        var scene = context.ActiveScene;
        var before = new List<Node>(scene.SelectedNodes);
        if (before.Count > 1)
        {
            MessageBox.Show("Bitte genau ein Ausgangsteil auswaehlen.", "Select Geometric Equals");
            return;
        }
        Node source = before.Count == 1 ? before[0] : context.ActiveNode;
        if (source == null)
        {
            MessageBox.Show("Bitte zuerst ein Ausgangsteil aktivieren.", "Select Geometric Equals");
            return;
        }
        Cursor oldCursor = Cursor.Current;
        bool applying = false;
        try
        {
            Cursor.Current = Cursors.WaitCursor;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            int compared = 0;
            var matches = new List<Node>();
            matches.Add(source);
            foreach (Node candidate in scene.Nodes)
            {
                if (candidate == null || candidate.Equals(source)) continue;
                compared++;
                if (source.Identical2(candidate) && !matches.Contains(candidate))
                    matches.Add(candidate);
            }
            double searchMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            applying = true;
            scene.SelectedNodes = matches;
            Cursor.Current = oldCursor;
            double selectionMs = timer.Elapsed.TotalMilliseconds;
            ResultDialog.ShowResult(matches.Count, compared, StartupMilliseconds, searchMs, selectionMs);
        }
        catch (Exception ex)
        {
            if (applying)
            {
                try { scene.SelectedNodes = before; } catch { }
            }
            Cursor.Current = oldCursor;
            MessageBox.Show("Die Suche konnte nicht abgeschlossen werden.\n" + ex.Message,
                "Select Geometric Equals", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { Cursor.Current = oldCursor; }
    }
}

}
