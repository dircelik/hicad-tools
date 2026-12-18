// Ribbon package. R4 source unchanged except assembly namespace.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Data;
using System.IO;
using ISD.BaseTypes;
using ISD.CAD.PartSrv;
using PartServer=ISD.CAD.PartSrv.PartSrv;
using System.Drawing;
using System.Windows.Forms;
using System.Text;
using ISD.Scripting;
using ISD.CAD.Data;
using ISD.CAD.Contexts;
using ISD.CAD.Interface;
using ISD.CAD.SheetMetal;
using Point = System.Drawing.Point;

namespace BulkAttributeEditorRibbonR4
{
    public enum SearchField { Sachnummer, PositionText }
    public enum ChangeField { PositionText, Material }
    public enum SheetRole { None,Main,Flange,BendZone }
    public static class PositionNumber
    {
        public static bool MarkedForReview(int before,int after)
        {return before>0&&(long)after==-(long)before;}
        public static string Display(int raw)
        {return Math.Abs((long)raw).ToString(CultureInfo.InvariantCulture);}
    }
    public static class SheetOwnership
    {
        public static bool Internal(PartRecord p) {return p.SheetRole==SheetRole.Flange||p.SheetRole==SheetRole.BendZone;}
        public static void Assign(List<PartRecord> records)
        {
            var index=FrozenBatch.Index(records);
            foreach(var part in records)
            {
                part.SheetOwnerUid="";
                if(!Internal(part))continue;
                var visited=new HashSet<string>(StringComparer.Ordinal);string parent=part.ParentUid;
                while(!String.IsNullOrEmpty(parent))
                {
                    if(!visited.Add(parent))throw new InvalidOperationException("Cyclic sheet hierarchy: "+part.Name);
                    PartRecord owner;if(!index.TryGetValue(parent,out owner))break;
                    if(owner.SheetRole==SheetRole.Main){part.SheetOwnerUid=owner.Uid;break;}
                    if(!Internal(owner))break;
                    parent=owner.ParentUid;
                }
            }
        }
    }
    public sealed class SelectionScope
    {
        private List<string> roots;
        private HashSet<string> preview;
        private string previewActive;
        public void Reset() {roots=null;preview=null;previewActive=null;}
        public List<string> Resolve(IEnumerable<string> selected,string active)
        {
            var current=new HashSet<string>(selected.Where(id=>!String.IsNullOrEmpty(id)),StringComparer.Ordinal);
            // A preview selection is output, not the input scope of the next search.
            if(roots!=null&&preview!=null&&current.SetEquals(preview)&&String.Equals(active,previewActive,StringComparison.Ordinal))
                return new List<string>(roots);
            if(current.Count==0&&!String.IsNullOrEmpty(active))current.Add(active);
            if(current.Count==0)throw new InvalidOperationException("Select parts or activate a part / assembly in HiCAD first.");
            roots=current.ToList();preview=null;return new List<string>(roots);
        }
        public void RecordPreview(IEnumerable<string> selected,string active)
        {preview=new HashSet<string>(selected,StringComparer.Ordinal);previewActive=active;}
        public static List<string> Expand(List<PartRecord> records,IEnumerable<string> selectedRoots)
        {
            var index=FrozenBatch.Index(records);
            var children=records.Where(p=>!String.IsNullOrEmpty(p.ParentUid)).ToLookup(p=>p.ParentUid,StringComparer.Ordinal);
            var result=new HashSet<string>(StringComparer.Ordinal);var queue=new Queue<string>();
            foreach(string id in selectedRoots)
            {
                if(!index.ContainsKey(id))throw new InvalidOperationException("A selected part is no longer available. Select it again.");
                if(result.Add(id))queue.Enqueue(id);
            }
            if(result.Count==0)throw new InvalidOperationException("Select parts or activate a part / assembly in HiCAD first.");
            while(queue.Count>0)foreach(var child in children[queue.Dequeue()])if(result.Add(child.Uid))queue.Enqueue(child.Uid);
            return result.ToList();
        }
    }
    public sealed class MaterialKey : IEquatable<MaterialKey>
    {
        public int StandardId,ItemId;
        public MaterialKey() {}
        public MaterialKey(int standard,int item) {StandardId=standard;ItemId=item;}
        public bool Equals(MaterialKey other) {return other!=null&&StandardId==other.StandardId&&ItemId==other.ItemId;}
        public override bool Equals(object other) {return Equals(other as MaterialKey);}
        public override int GetHashCode() {return StandardId*397^ItemId;}
        public override string ToString() {return StandardId+":"+ItemId;}
        public MaterialKey Copy() {return new MaterialKey(StandardId,ItemId);}
    }
    public sealed class MaterialChoice
    {
        public MaterialKey Key;
        public string Label;
        public override string ToString() {return Label;}
    }
    public sealed class PartRecord
    {
        public string Uid,Name,Sachnummer,PositionText,ParentUid,Kind,BomState,MaterialLabel;
        public SheetRole SheetRole;
        public string SheetOwnerUid="";
        public MaterialKey Material=new MaterialKey();
        public int Number;
        public bool Locked,Relevant,MaterialEditable;
        public PartRecord Copy() {var copy=(PartRecord)MemberwiseClone();copy.Material=Material.Copy();return copy;}
    }
    public sealed class NewValue
    {
        public ChangeField Field;
        public string Text,Label;
        public MaterialKey Material;
        public static NewValue ForText(string text)
        {ValidateText(text);return new NewValue {Field=ChangeField.PositionText,Text=text,Label=text};}
        public static NewValue ForMaterial(MaterialChoice choice)
        {
            if(choice==null||choice.Key==null||choice.Key.StandardId<=0||choice.Key.ItemId<=0)throw new ArgumentException("Choose a material from the catalogue list.");
            return new NewValue {Field=ChangeField.Material,Material=choice.Key.Copy(),Label=choice.Label};
        }
        public NewValue Copy() {return new NewValue {Field=Field,Text=Text,Label=Label,Material=Material==null?null:Material.Copy()};}
        public static void ValidateText(string text)
        {
            if(String.IsNullOrWhiteSpace(text))throw new ArgumentException("Enter a non-empty value.");
            if(text.Any(Char.IsControl))throw new ArgumentException("Use a single-line value without control characters.");
        }
        public bool Same(PartRecord p) {return Field==ChangeField.PositionText?String.Equals(p.PositionText,Text,StringComparison.Ordinal):p.Material.Equals(Material);}
        public string Existing(PartRecord p) {return Field==ChangeField.PositionText?p.PositionText:p.MaterialLabel;}
    }
    public enum RowState { ChooseValue,AlreadySame,Locked,Unsupported,Excluded,Ready }
    public sealed class PreviewRow
    {
        public PartRecord Part;
        public RowState State;
        public bool Checked {get {return State==RowState.Ready;}}
        public bool Editable {get {return State==RowState.Ready||State==RowState.Excluded;}}
        public string Current,New;
    }
    public sealed class PreviewPlan
    {
        public List<PartRecord> Before,Matches;
        public SearchField SearchField;
        public string Find;
        public NewValue Target;
        public readonly HashSet<string> Excluded=new HashSet<string>(StringComparer.Ordinal);
        public static PreviewPlan Create(List<PartRecord> records,SearchField field,string find,IEnumerable<string> scope)
        {
            NewValue.ValidateText(find);FrozenBatch.Index(records);
            var ids=scope==null?null:new HashSet<string>(scope,StringComparer.Ordinal);
            if(ids!=null&&ids.Count==0)throw new ArgumentException("No parts are selected. Select parts first or search the entire drawing.");
            var snapshot=records.Select(p=>p.Copy()).ToList();
            return new PreviewPlan {Before=snapshot,SearchField=field,Find=find,
                Matches=snapshot.Where(p=>(ids==null||ids.Contains(p.Uid))&&String.Equals(field==SearchField.Sachnummer?p.Sachnummer:p.PositionText,find,StringComparison.Ordinal)).ToList()};
        }
        public List<PreviewRow> Rows()
        {
            return Matches.Select(p=>new PreviewRow {Part=p,Current=Target==null?"":Target.Existing(p),New=Target==null?"":Target.Label,
                State=Target==null?RowState.ChooseValue:Target.Same(p)?RowState.AlreadySame:p.Locked?RowState.Locked:
                    Target.Field==ChangeField.Material&&!p.MaterialEditable?RowState.Unsupported:Excluded.Contains(p.Uid)?RowState.Excluded:RowState.Ready}).ToList();
        }
        public void SetChecked(string uid,bool selected)
        {
            var row=Rows().FirstOrDefault(r=>r.Part.Uid==uid);
            if(row==null||!row.Editable)return;
            if(selected)Excluded.Remove(uid);else Excluded.Add(uid);
        }
        public void SetAll(bool selected)
        {foreach(var row in Rows().Where(r=>r.Editable)){if(selected)Excluded.Remove(row.Part.Uid);else Excluded.Add(row.Part.Uid);}}
        public FrozenBatch Freeze()
        {
            if(Target==null)throw new InvalidOperationException("Choose the new value first.");
            var targets=Rows().Where(r=>r.Checked).Select(r=>r.Part.Uid).ToList();
            if(targets.Count==0)throw new InvalidOperationException("No changes are checked. Already-same and unavailable rows are not processed.");
            return new FrozenBatch {Before=Before.Select(p=>p.Copy()).ToList(),Target=Target.Copy(),Targets=targets};
        }
    }
    public sealed class FrozenBatch
    {
        public List<PartRecord> Before;
        public NewValue Target;
        public List<string> Targets;
        public List<NumberReview> NumberReviews(List<PartRecord> records)
        {
            var result=new List<NumberReview>();
            if(Target.Field!=ChangeField.Material)return result;
            var actual=Index(records);var ids=new HashSet<string>(Targets,StringComparer.Ordinal);
            foreach(var b in Before)
            {
                PartRecord p;
                if(ids.Contains(b.Uid)&&actual.TryGetValue(b.Uid,out p)&&PositionNumber.MarkedForReview(b.Number,p.Number))
                    result.Add(new NumberReview {Uid=b.Uid,Name=b.Name,Number=b.Number,RawNumber=p.Number});
            }
            return result;
        }
        public Dictionary<string,string> MaterialFollowers()
        {
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            if(Target.Field!=ChangeField.Material)return result;
            var ids=new HashSet<string>(Targets,StringComparer.Ordinal);
            var mainIds=new HashSet<string>(Before.Where(p=>ids.Contains(p.Uid)&&p.SheetRole==SheetRole.Main).Select(p=>p.Uid),StringComparer.Ordinal);
            foreach(var p in Before)
                if(SheetOwnership.Internal(p)&&!String.IsNullOrEmpty(p.SheetOwnerUid)&&mainIds.Contains(p.SheetOwnerUid))result.Add(p.Uid,p.SheetOwnerUid);
            return result;
        }
        public static Dictionary<string,PartRecord> Index(IEnumerable<PartRecord> records)
        {
            var result=new Dictionary<string,PartRecord>(StringComparer.Ordinal);
            foreach(var p in records)
            {
                if(p==null||String.IsNullOrEmpty(p.Uid)||p.Material==null||result.ContainsKey(p.Uid))throw new InvalidOperationException("Incomplete or duplicate part identity. Run Find & Select again.");
                result.Add(p.Uid,p);
            }
            return result;
        }
        public List<ValueDifference> Differences(List<PartRecord> records,bool after,int limit)
        {
            var actual=Index(records);var ids=new HashSet<string>(Targets,StringComparer.Ordinal);
            var followers=MaterialFollowers();var differences=new List<ValueDifference>();
            if(actual.Count!=Before.Count)differences.Add(new ValueDifference {Field="Drawing node count",Expected=Before.Count.ToString(),Actual=actual.Count.ToString(),Name="Drawing",Uid=""});
            foreach(var b in Before)
            {
                if(differences.Count>=limit)break;
                PartRecord p;
                if(!actual.TryGetValue(b.Uid,out p)){differences.Add(new ValueDifference {Uid=b.Uid,Name=b.Name,Field="Node",Expected="Present",Actual="Missing"});continue;}
                bool target=after&&ids.Contains(b.Uid);
                string text=target&&Target.Field==ChangeField.PositionText?Target.Text:b.PositionText;
                MaterialKey material=after&&Target.Field==ChangeField.Material&&(target||followers.ContainsKey(b.Uid))?Target.Material:b.Material;
                string scope=ids.Contains(b.Uid)?"Checked part":followers.ContainsKey(b.Uid)?"Owned sheet component":"Outside checked parts";
                Action<string,string,string> check=delegate(string field,string expected,string value)
                {
                    if(!String.Equals(expected,value,StringComparison.Ordinal)&&differences.Count<limit)
                        differences.Add(new ValueDifference {Uid=b.Uid,Name=b.Name,Field=field,Expected=expected,Actual=value,Scope=scope});
                };
                check("Position text",text,p.PositionText);check("Material ID",material.ToString(),p.Material.ToString());
                // HiCAD uses a negative item number to mark a modified part for review.
                // Accept only positive -> same negative on checked material targets after writing.
                // Prechecks, rollback and all unchecked nodes keep an exact signed-number comparison.
                bool reviewOnly=target&&Target.Field==ChangeField.Material&&PositionNumber.MarkedForReview(b.Number,p.Number);
                if(!reviewOnly)check("Position number",b.Number.ToString(),p.Number.ToString());
                check("Sachnummer",b.Sachnummer,p.Sachnummer);check("Part name",b.Name,p.Name);
                check("Parent UID",b.ParentUid,p.ParentUid);check("Node type",b.Kind,p.Kind);check("BOM relevance",b.Relevant.ToString(),p.Relevant.ToString());
                check("BOM state",b.BomState,p.BomState);check("Sheet role",b.SheetRole.ToString(),p.SheetRole.ToString());check("Sheet owner",b.SheetOwnerUid,p.SheetOwnerUid);
            }
            return differences;
        }
        public void Verify(List<PartRecord> records,bool after)
        {
            var differences=Differences(records,after,1);
            if(differences.Count>0)throw new InvalidOperationException(differences[0].Message());
            if(after)return;
            var ids=new HashSet<string>(Targets,StringComparer.Ordinal);var followers=MaterialFollowers();
            foreach(var p in records)
                if(ids.Contains(p.Uid)&&(p.Locked||(Target.Field==ChangeField.Material&&!p.MaterialEditable))||
                    followers.ContainsKey(p.Uid)&&p.Locked&&!Target.Same(p))
                    throw new InvalidOperationException("A checked part or its sheet component is now locked or unavailable: "+p.Name);
        }
        public bool Restored(List<PartRecord> records)
        {
            try {new FrozenBatch {Before=Before,Targets=new List<string>(),Target=Target}.Verify(records,false);return true;}
            catch {return false;}
        }
    }
    public interface IBatchHost
    {
        List<PartRecord> Capture();
        void BeginUndo();void EndUndo();bool UndoBatch();
        void Write(string uid,NewValue value);
    }
    public sealed class BatchResult
    {
        public bool Completed,RollbackAttempted,RollbackVerified;
        public int Written;
        public string Error;
        public List<ValueDifference> Differences=new List<ValueDifference>();
        public List<NumberReview> NumberReviews=new List<NumberReview>();
    }
    public sealed class NumberReview
    {
        public string Uid,Name;
        public int Number,RawNumber;
    }
    public sealed class ValueDifference
    {
        public string Uid,Name,Field,Expected,Actual,Scope;
        public string Message() {return Field+" mismatch on "+Name+" ["+Uid+"]: expected '"+Expected+"', actual '"+Actual+"'.";}
    }
    public static class BatchRunner
    {
        public static BatchResult Run(FrozenBatch batch,IBatchHost host)
        {
            var result=new BatchResult();bool begun=false,ended=false;
            try
            {
                if(batch.Targets.Count==0)throw new InvalidOperationException("No checked changes.");
                if(batch.Targets.Distinct(StringComparer.Ordinal).Count()!=batch.Targets.Count)throw new InvalidOperationException("Duplicate target identities.");
                var before=FrozenBatch.Index(batch.Before);
                if(batch.Targets.Any(id=>!before.ContainsKey(id)||batch.Target.Same(before[id])))throw new InvalidOperationException("A target is missing or already has the new value.");
                batch.Verify(host.Capture(),false);
                host.BeginUndo();begun=true;
                foreach(var id in batch.Targets){host.Write(id,batch.Target);result.Written++;}
                batch.Verify(host.Capture(),true);
            }
            catch(Exception error){result.Error=error.Message;}
            finally
            {
                if(begun)try{host.EndUndo();ended=true;}
                catch(Exception error){result.Error=(result.Error==null?"":result.Error+"\n")+"Undo recording could not be resumed: "+error.Message;}
            }
            if(result.Error==null)
            {
                try
                {
                    var final=host.Capture();batch.Verify(final,true);
                    result.NumberReviews=batch.NumberReviews(final);result.Completed=true;return result;
                }
                catch(Exception error){result.Error=error.Message;}
            }
            if(!begun)return result;
            bool changed=true;
            try
            {
                var attempted=host.Capture();
                result.Differences=batch.Differences(attempted,true,200);
                changed=!batch.Restored(attempted);
            }
            catch(Exception error){result.Error+="\nPost-attempt diagnostic capture failed: "+error.Message;}
            if(changed&&ended)
            {
                result.RollbackAttempted=true;
                try{bool undone=host.UndoBatch();result.RollbackVerified=undone&&batch.Restored(host.Capture());}
                catch(Exception error){result.Error+="\nRollback could not be verified: "+error.Message;}
            }
            return result;
        }
    }
}

namespace BulkAttributeEditorRibbonR4
{
    public sealed class MaterialCatalog
    {
        private PartServer server;
        private readonly Dictionary<int,DataTable> tables=new Dictionary<int,DataTable>();
        private readonly Dictionary<MaterialKey,string> labels=new Dictionary<MaterialKey,string>();
        private PartServer Server {get {return server??(server=new PartServer());}}
        public List<MaterialChoice> LoadAluminium()
        {
            TableInfo info=Server.GetTable("ALUMINIUMLEGIERUNGEN",false);
            if(info==null)info=Server.TableInfos.FirstOrDefault(t=>String.Equals(Path.GetFileNameWithoutExtension(t.Name),"ALUMINIUMLEGIERUNGEN",StringComparison.OrdinalIgnoreCase));
            if(info==null)throw new InvalidOperationException("The aluminium-alloy catalogue table was not found. Use Browse Catalogue to select a real HiCAD material.");
            DataTable table=info.GetData();tables[info.Id]=table;
            if(!table.Columns.Contains("ID"))throw new InvalidOperationException("The material table has no ID column.");
            var choices=new List<MaterialChoice>();
            foreach(DataRow row in table.Rows)
            {
                if(row.RowState==DataRowState.Deleted||row.IsNull("ID"))continue;
                int id=Convert.ToInt32(row["ID"],CultureInfo.InvariantCulture);
                var key=new MaterialKey(info.Id,id);
                if(id<=0||!Server.ItemAvailable(new StandardItem(info.Id,id)))continue;
                string label=RowLabel(row);if(String.IsNullOrWhiteSpace(label))label=info.DisplayName+" #"+id;
                choices.Add(new MaterialChoice {Key=key,Label=label});labels[key.Copy()]=label;
            }
            // Equal visible names can represent distinct catalogue records. Keep them distinct.
            foreach(var group in choices.GroupBy(c=>c.Label,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))
                foreach(var choice in group)choice.Label+=" ["+choice.Key+"]";
            return choices.OrderBy(c=>c.Label,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public bool Available(MaterialKey key)
        {return key!=null&&key.StandardId>0&&key.ItemId>0&&Server.ItemAvailable(new StandardItem(key.StandardId,key.ItemId));}
        public string Describe(MaterialKey key)
        {
            if(key==null||key.StandardId<=0||key.ItemId<=0)return "Not assigned";
            string label;if(labels.TryGetValue(key,out label))return label;
            try
            {
                DataTable table;
                if(!tables.TryGetValue(key.StandardId,out table))
                {table=Server.GetTable(key.StandardId).GetData();tables.Add(key.StandardId,table);}
                foreach(DataRow row in table.Rows)
                {
                    if(row.RowState==DataRowState.Deleted||!table.Columns.Contains("ID")||row.IsNull("ID"))continue;
                    if(Convert.ToInt32(row["ID"],CultureInfo.InvariantCulture)!=key.ItemId)continue;
                    label=RowLabel(row);if(!String.IsNullOrWhiteSpace(label)){labels[key.Copy()]=label;return label;}
                }
            }
            catch { /* Retain the exact catalogue identity even if its descriptive table is unavailable. */ }
            return "Catalogue "+key;
        }
        private static string RowLabel(DataRow row)
        {
            foreach(string name in new[]{"BZ_2004","MATERIAL","BZ"})
                if(row.Table.Columns.Contains(name)&&!row.IsNull(name))
                {string text=Convert.ToString(row[name],CultureInfo.CurrentCulture);if(!String.IsNullOrWhiteSpace(text))return text;}
            return String.Empty;
        }
    }
}

namespace BulkAttributeEditorRibbonR4
{
    public sealed class EditorPanel : Form
    {
        public const string PanelName="BulkAttributeEditorTrialPanel";
        private static readonly Color Ink=Color.FromArgb(21,45,60),Accent=Color.FromArgb(0,125,139),Muted=Color.FromArgb(92,112,125),Background=Color.FromArgb(242,246,248),Line=Color.FromArgb(216,226,232);
        public readonly ComboBox SearchBy=new ComboBox(),ChangeBy=new ComboBox(),MaterialValue=new ComboBox();
        public readonly TextBox FindText=new TextBox(),PositionValue=new TextBox();
        public readonly CheckBox SelectedOnly=new CheckBox();
        private readonly Label newCaption,summary,status;
        private readonly DataGridView table;
        private readonly Button find,apply,all,none,browse;
        private readonly List<MaterialChoice> materials=new List<MaterialChoice>();
        private readonly ToolTip statusHint=new ToolTip {AutoPopDelay=30000};
        private bool filling,filtering;
        public bool Busy {get;private set;}
        public bool SelectionUpdatePending;
        public readonly SelectionScope Scope=new SelectionScope();
        public object ScopeScene;
        public PreviewPlan Plan;
        public object SourceScene;
        public event EventHandler FindRequested,ApplyRequested,SelectionRequested,BrowseRequested;
        public SearchField SelectedSearch {get {return SearchBy.SelectedIndex==0?SearchField.Sachnummer:SearchField.PositionText;}}
        public ChangeField SelectedChange {get {return ChangeBy.SelectedIndex==0?ChangeField.Material:ChangeField.PositionText;}}

        public EditorPanel()
        {
            Name=PanelName;Text="Bulk Attribute Editor — R4";Font=new Font("Segoe UI",10);BackColor=Background;
            ClientSize=new Size(860,700);FormBorderStyle=FormBorderStyle.FixedToolWindow;MaximizeBox=false;MinimizeBox=false;
            TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterScreen;
            var header=new Panel {Dock=DockStyle.Top,Height=84,BackColor=Ink};
            header.Controls.Add(Label("HiCAD  /  ATTRIBUTE TOOLS",9,true,24,12,Color.FromArgb(126,219,220)));
            header.Controls.Add(Label("Bulk Attribute Editor",21,true,22,34,Color.White));Controls.Add(header);

            var search=new Panel {Location=new Point(18,98),Size=new Size(824,86),BackColor=Color.White};
            search.Controls.Add(Label("SEARCH BY",8.5f,true,14,10,Muted));search.Controls.Add(Label("FIND — EXACT VALUE",8.5f,true,242,10,Muted));
            SearchBy.DropDownStyle=ComboBoxStyle.DropDownList;SearchBy.Items.AddRange(new object[]{"Sachnummer","Position Text"});SearchBy.SelectedIndex=0;
            SearchBy.SetBounds(14,35,210,28);FindText.SetBounds(242,35,355,28);FindText.AccessibleName="Find exact value";
            SelectedOnly.Text="Selected parts only";SelectedOnly.SetBounds(611,35,199,27);SelectedOnly.ForeColor=Ink;
            var hints=new ToolTip();hints.SetToolTip(SelectedOnly,"Includes all descendants of selected assemblies. If no multiple selection exists, uses the active part / assembly. Preview highlighting does not replace the saved search scope.");
            Disposed+=delegate {hints.Dispose();statusHint.Dispose();};
            search.Controls.Add(SearchBy);search.Controls.Add(FindText);search.Controls.Add(SelectedOnly);Controls.Add(search);

            var change=new Panel {Location=new Point(18,196),Size=new Size(824,86),BackColor=Color.White};
            change.Controls.Add(Label("CHANGE FIELD",8.5f,true,14,10,Muted));newCaption=Label("ALUMINIUM MATERIAL — TYPE TO FILTER",8.5f,true,242,10,Muted);change.Controls.Add(newCaption);
            ChangeBy.DropDownStyle=ComboBoxStyle.DropDownList;ChangeBy.Items.AddRange(new object[]{"Material","Position Text"});ChangeBy.SelectedIndex=0;
            ChangeBy.SetBounds(14,35,210,28);PositionValue.SetBounds(242,35,408,28);PositionValue.AccessibleName="New position text";
            MaterialValue.SetBounds(242,35,408,28);MaterialValue.DropDownStyle=ComboBoxStyle.DropDown;MaterialValue.IntegralHeight=false;MaterialValue.DropDownHeight=255;MaterialValue.AccessibleName="New catalogue material";
            browse=Button("Browse Catalogue",new Rectangle(665,33,145,31),false);
            browse.Click+=delegate {if(BrowseRequested!=null)BrowseRequested(this,EventArgs.Empty);};
            change.Controls.Add(ChangeBy);change.Controls.Add(PositionValue);change.Controls.Add(MaterialValue);change.Controls.Add(browse);Controls.Add(change);

            Controls.Add(Label("PREVIEW  /  UNCHECK PARTS TO EXCLUDE THEM",9,true,22,307,Muted));
            all=Button("Select All",new Rectangle(570,294,128,30),false);none=Button("Clear All",new Rectangle(708,294,134,30),false);
            all.Click+=delegate {if(Plan!=null){Plan.SetAll(true);RebuildRows(true);}};
            none.Click+=delegate {if(Plan!=null){Plan.SetAll(false);RebuildRows(true);}};Controls.Add(all);Controls.Add(none);
            summary=Label("Run Find & Select to preview matching parts.",9,false,22,338,Muted);summary.AutoSize=false;summary.Size=new Size(816,22);Controls.Add(summary);
            table=new DataGridView {Location=new Point(18,364),Size=new Size(824,190),AllowUserToAddRows=false,AllowUserToDeleteRows=false,
                AllowUserToResizeRows=false,RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,
                AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,
                EnableHeadersVisualStyles=false,GridColor=Line,EditMode=DataGridViewEditMode.EditOnEnter};
            table.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(225,234,239);table.ColumnHeadersDefaultCellStyle.ForeColor=Ink;
            table.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI",9,FontStyle.Bold);table.DefaultCellStyle.Font=new Font("Segoe UI",9);
            table.DefaultCellStyle.ForeColor=Ink;table.DefaultCellStyle.SelectionBackColor=Color.FromArgb(218,239,239);table.DefaultCellStyle.SelectionForeColor=Ink;
            var tick=new DataGridViewCheckBoxColumn {Name="Use",HeaderText="Use",Width=42,AutoSizeMode=DataGridViewAutoSizeColumnMode.None};table.Columns.Add(tick);
            table.Columns.Add("Part","Sachnummer / Part");table.Columns.Add("Number","Pos. no.");table.Columns.Add("Current","Current value");table.Columns.Add("New","New value");table.Columns.Add("State","State");
            table.Columns[1].FillWeight=27;table.Columns[2].FillWeight=11;table.Columns[3].FillWeight=23;table.Columns[4].FillWeight=23;table.Columns[5].FillWeight=16;
            for(int i=1;i<table.Columns.Count;i++)table.Columns[i].ReadOnly=true;
            table.CurrentCellDirtyStateChanged+=delegate {if(table.IsCurrentCellDirty&&table.CurrentCell!=null&&table.CurrentCell.ColumnIndex==0)table.CommitEdit(DataGridViewDataErrorContexts.Commit);};
            table.CellValueChanged+=TickChanged;Controls.Add(table);
            status=Label("Enter a search value and choose the property and new value.",9,false,22,566,Muted);status.AutoSize=false;status.Size=new Size(814,47);Controls.Add(status);
            find=Button("Find & Select",new Rectangle(18,622,300,40),false);apply=Button("Apply Changes (0)",new Rectangle(336,622,506,40),true);
            find.Click+=delegate {if(FindRequested!=null)FindRequested(this,EventArgs.Empty);};
            apply.Click+=delegate {table.EndEdit();if(ApplyRequested!=null)ApplyRequested(this,EventArgs.Empty);};Controls.Add(find);Controls.Add(apply);
            Controls.Add(Label("Exact / case-sensitive search. Material edits may mark position numbers for review. SZA files are not renamed.",8.5f,false,22,676,Muted));
            SearchBy.SelectedIndexChanged+=InvalidateSearch;FindText.TextChanged+=InvalidateSearch;SelectedOnly.CheckedChanged+=InvalidateSearch;
            ChangeBy.SelectedIndexChanged+=delegate {UpdateValueControls();TargetChanged();};
            PositionValue.TextChanged+=delegate {TargetChanged();};
            MaterialValue.TextUpdate+=FilterMaterials;MaterialValue.SelectedIndexChanged+=delegate {if(!filtering)TargetChanged();};
            MaterialValue.TextChanged+=delegate {if(!filtering)TargetChanged();};
            FormClosing+=delegate(object sender,FormClosingEventArgs e) {if(Busy)e.Cancel=true;};
            UpdateValueControls();UpdateSummary();
        }
        private static Label Label(string text,float size,bool bold,int x,int y,Color color)
        {return new Label {Text=text,AutoSize=true,Location=new Point(x,y),ForeColor=color,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};}
        private static Button Button(string text,Rectangle bounds,bool primary)
        {
            var b=new Button {Text=text,AccessibleName=text,Bounds=bounds,Font=new Font("Segoe UI",9.5f,FontStyle.Bold),FlatStyle=FlatStyle.Flat,
                UseVisualStyleBackColor=false,BackColor=primary?Accent:Color.White,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=primary?0:1;b.FlatAppearance.BorderColor=Line;
            if(primary)b.EnabledChanged+=delegate {b.BackColor=b.Enabled?Accent:Line;b.ForeColor=b.Enabled?Color.White:Muted;};
            return b;
        }
        public void LoadMaterials(IEnumerable<MaterialChoice> choices)
        {
            string text=MaterialValue.Text;filtering=true;
            try {materials.Clear();materials.AddRange(choices);MaterialValue.Items.Clear();MaterialValue.Items.AddRange(materials.Cast<object>().ToArray());MaterialValue.SelectedIndex=-1;MaterialValue.Text=text;}
            finally {filtering=false;}
            TargetChanged();
        }
        public void AddAndSelectMaterial(MaterialChoice choice)
        {
            if(!materials.Any(m=>m.Key.Equals(choice.Key)))
            {
                if(materials.Any(m=>String.Equals(m.Label,choice.Label,StringComparison.CurrentCultureIgnoreCase)))
                    choice=new MaterialChoice {Key=choice.Key.Copy(),Label=choice.Label+" ["+choice.Key+"]"};
                materials.Add(choice);
            }
            filtering=true;
            try {MaterialValue.Items.Clear();MaterialValue.Items.AddRange(materials.Cast<object>().ToArray());MaterialValue.SelectedItem=materials.First(m=>m.Key.Equals(choice.Key));}
            finally {filtering=false;}
            TargetChanged();
        }
        private void FilterMaterials(object sender,EventArgs e)
        {
            if(filtering)return;string text=MaterialValue.Text;int caret=MaterialValue.SelectionStart;filtering=true;
            try
            {
                MaterialValue.BeginUpdate();MaterialValue.Items.Clear();
                MaterialValue.Items.AddRange(materials.Where(m=>m.Label.IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0).Cast<object>().ToArray());
                MaterialValue.Text=text;MaterialValue.SelectionStart=Math.Min(caret,text.Length);MaterialValue.SelectionLength=0;
                if(MaterialValue.Focused)MaterialValue.DroppedDown=true;
            }
            finally {MaterialValue.EndUpdate();filtering=false;}
            TargetChanged();
        }
        public NewValue ReadTarget()
        {
            if(SelectedChange==ChangeField.PositionText)return NewValue.ForText(PositionValue.Text);
            var selected=MaterialValue.SelectedItem as MaterialChoice;
            if(selected!=null&&String.Equals(selected.Label,MaterialValue.Text,StringComparison.Ordinal))return NewValue.ForMaterial(selected);
            var matches=materials.Where(m=>String.Equals(m.Label,MaterialValue.Text,StringComparison.CurrentCultureIgnoreCase)).ToList();
            if(matches.Count!=1)throw new ArgumentException("Choose a material from the catalogue dropdown or Browse Catalogue.");
            return NewValue.ForMaterial(matches[0]);
        }
        private void UpdateValueControls()
        {
            bool material=SelectedChange==ChangeField.Material;MaterialValue.Visible=material;browse.Visible=material;PositionValue.Visible=!material;
            newCaption.Text=material?"ALUMINIUM MATERIAL — TYPE TO FILTER":"NEW POSITION TEXT";
        }
        private void InvalidateSearch(object sender,EventArgs e)
        {
            Plan=null;SourceScene=null;table.Rows.Clear();UpdateSummary();
            SetStatus("Search changed. Run Find & Select again.",false);
        }
        private void TargetChanged()
        {
            if(Plan==null){UpdateSummary();return;}
            try {Plan.Target=ReadTarget();}catch {Plan.Target=null;}
            RebuildRows(true);
        }
        public void ShowPlan(PreviewPlan plan,object scene)
        {
            Plan=plan;SourceScene=scene;
            try {plan.Target=ReadTarget();}catch {plan.Target=null;}
            RebuildRows(false);
            SetStatus(plan.Matches.Count==0?"No exact matches found.":plan.Target==null?
                "Matches found. Choose the new value to see which rows need a change.":"Review the checked rows. Same values are skipped; uncheck unwanted parts.",false);
        }
        private void RebuildRows(bool notifySelection)
        {
            filling=true;
            try
            {
                int scroll=table.FirstDisplayedScrollingRowIndex;table.Rows.Clear();
                if(Plan!=null)foreach(var row in Plan.Rows())
                {
                    string current=Plan.Target==null?(SelectedChange==ChangeField.Material?row.Part.MaterialLabel:row.Part.PositionText):row.Current;
                    int i=table.Rows.Add(row.Checked,String.IsNullOrEmpty(row.Part.Sachnummer)?row.Part.Name:row.Part.Sachnummer,PositionNumber.Display(row.Part.Number),current,row.New,StateText(row.State));
                    table.Rows[i].Tag=row.Part.Uid;table.Rows[i].Cells[0].ReadOnly=!row.Editable;
                    table.Rows[i].Cells[2].ToolTipText=row.Part.Number<0?"Marked for review by HiCAD. Raw API value: "+row.Part.Number:"Position number: "+row.Part.Number;
                    table.Rows[i].DefaultCellStyle.ForeColor=row.Editable?Ink:Muted;
                    table.Rows[i].Cells[0].ToolTipText=row.Editable?"Check to include; uncheck to exclude.":StateText(row.State);
                }
                if(scroll>=0&&scroll<table.Rows.Count)table.FirstDisplayedScrollingRowIndex=scroll;
            }
            finally {filling=false;}
            UpdateSummary();if(notifySelection&&SelectionRequested!=null)SelectionRequested(this,EventArgs.Empty);
        }
        private void TickChanged(object sender,DataGridViewCellEventArgs e)
        {
            if(filling||Busy||Plan==null||e.RowIndex<0||e.ColumnIndex!=0)return;
            var gridRow=table.Rows[e.RowIndex];string uid=gridRow.Tag as string;
            Plan.SetChecked(uid,Convert.ToBoolean(gridRow.Cells[0].Value));
            var row=Plan.Rows().First(r=>r.Part.Uid==uid);gridRow.Cells[5].Value=StateText(row.State);UpdateSummary();
            if(SelectionRequested!=null)SelectionRequested(this,EventArgs.Empty);
        }
        private static string StateText(RowState state)
        {
            switch(state){case RowState.AlreadySame:return "Already same";case RowState.Locked:return "Locked";case RowState.Unsupported:return "Not editable";
                case RowState.Excluded:return "Excluded";case RowState.Ready:return "Ready";default:return "Choose value";}
        }
        public List<string> HighlightedIds()
        {return Plan==null?new List<string>():Plan.Target==null?Plan.Matches.Select(p=>p.Uid).ToList():Plan.Rows().Where(r=>r.Checked).Select(r=>r.Part.Uid).ToList();}
        private void UpdateSummary()
        {
            var rows=Plan==null?new List<PreviewRow>():Plan.Rows();int ready=rows.Count(r=>r.Checked);
            summary.Text=Plan==null?"Run Find & Select to preview matching parts.":
                "Found "+rows.Count+"    /    Same "+rows.Count(r=>r.State==RowState.AlreadySame)+"    /    Excluded "+rows.Count(r=>r.State==RowState.Excluded)+
                "    /    Unavailable "+rows.Count(r=>r.State==RowState.Locked||r.State==RowState.Unsupported)+"    /    To change "+ready;
            apply.Text="Apply Changes ("+ready+")";apply.Enabled=!Busy&&ready>0;
            find.Enabled=!Busy;all.Enabled=none.Enabled=!Busy&&rows.Any(r=>r.Editable);browse.Enabled=!Busy;
        }
        public void SetBusy(bool busy)
        {
            Busy=busy;SearchBy.Enabled=FindText.Enabled=SelectedOnly.Enabled=ChangeBy.Enabled=MaterialValue.Enabled=PositionValue.Enabled=table.Enabled=!busy;UpdateSummary();
        }
        public void SetStatus(string text,bool error)
        {if(!IsDisposed){status.Text=text;status.AccessibleDescription=text;statusHint.SetToolTip(status,text);status.ForeColor=error?Color.FromArgb(160,55,41):Muted;}}
        public void Finish(FrozenBatch batch,BatchResult result,string message)
        {
            filling=true;
            try
            {
                var targets=new HashSet<string>(batch.Targets,StringComparer.Ordinal);
                foreach(DataGridViewRow row in table.Rows)
                {
                    row.Cells[0].ReadOnly=true;
                    if(targets.Contains(row.Tag as string))row.Cells[5].Value=result.Completed?"Updated":result.RollbackVerified?"Restored":"Review";
                }
            }
            finally {filling=false;}
            Plan=null;SourceScene=null;UpdateSummary();summary.Text=result.Completed?"Updated "+batch.Targets.Count+" checked part(s). Run Find & Select for another batch.":"Batch stopped. Review the result below.";
            SetStatus(message,!result.Completed);
        }
        public void ClearOnError(string message)
        {Plan=null;SourceScene=null;table.Rows.Clear();UpdateSummary();SetStatus(message,true);}
    }
}

namespace BulkAttributeEditorRibbonR4
{
    public sealed class NativeHost : IBatchHost
    {
        private readonly Scene scene;
        private readonly MaterialCatalog catalog;
        public NativeHost(Scene drawing,MaterialCatalog materials) {scene=drawing;catalog=materials;}
        private void CheckScene()
        {if(scene==null||!scene.Valid||!scene.Active)throw new InvalidOperationException("The source drawing is no longer active. Run Find & Select again.");}
        private static SheetRole ReadSheetRole(Node node)
        {
            if(node.Type.ToString()!="SheetMetal")return SheetRole.None;
            var info=SheetMetalInfo.FromNode(node);
            if(info==null)return SheetRole.None;
            if(info.IsSheetMain)return SheetRole.Main;
            if(info.IsSheetFlange)return SheetRole.Flange;
            return info.IsBendingZone?SheetRole.BendZone:SheetRole.None;
        }
        public static bool EditableMaterial(Node node,SheetRole role)
        {
            var part=node as Part;
            if(part==null||part.IsStandardPart||role==SheetRole.Flange||role==SheetRole.BendZone)return false;
            switch(node.Type.ToString())
            {
                case "Part":case "Beam":case "SeriesBeam":case "BarElement":
                case "SheetMetal":case "SteelPlate":case "ElongatedPlate":case "FreeSurfaces":return true;
                default:return false;
            }
        }
        public List<PartRecord> Capture()
        {
            CheckScene();var records=new List<PartRecord>();
            foreach(Node node in scene.Nodes)
            {
                if(node==null||!node.Exists)throw new InvalidOperationException("A drawing node could not be read.");
                Node parent=node.Parent;var bom=node.BomRelevanceState;
                StandardItem material=node.Properties.Material;
                SheetRole role=ReadSheetRole(node);
                var key=material==null?new MaterialKey():new MaterialKey(material.StandardId,material.ItemId);
                records.Add(new PartRecord {Uid=node.UID,Name=node.Name??"",Sachnummer=node.AttributeSet.GetValue<string>("$BB")??"",
                    PositionText=node.AttributeSet.GetValue<string>("$PTXT")??"",Material=key,MaterialLabel=catalog.Describe(key),
                    Number=node.Properties.ItemNumber,ParentUid=parent==null?"":parent.UID,Kind=node.Type.ToString(),
                    Locked=node.IsLocked||node.IsLockedAgainstProcessing,Relevant=node.IsPartsListRelevant,
                    BomState=bom.HasValue?bom.Value.ToString():"",MaterialEditable=EditableMaterial(node,role),SheetRole=role});
            }
            CheckScene();SheetOwnership.Assign(records);return records;
        }
        public void BeginUndo()
        {CheckScene();if(Undo.Paused)throw new InvalidOperationException("Undo recording is already paused. Finish the active command first.");Undo.Pause();}
        public void EndUndo() {CheckScene();Undo.Resume();}
        public bool UndoBatch() {CheckScene();return !Undo.Paused&&Undo.CanStepBack&&Undo.StepBack();}
        public void Write(string uid,NewValue value)
        {
            CheckScene();Node node=scene.NodeByUID(uid);
            if(node==null||!node.Exists||node.IsLocked||node.IsLockedAgainstProcessing)throw new InvalidOperationException("A checked part is missing or locked.");
            if(value.Field==ChangeField.PositionText)
            {
                if(!String.Equals(node.AttributeSet.GetValue<string>("$PTXT")??"",value.Text,StringComparison.Ordinal))
                    node.AttributeSet.SetValue<string>("$PTXT",value.Text);
            }
            else
            {
                if(!EditableMaterial(node,ReadSheetRole(node))||!catalog.Available(value.Material))throw new InvalidOperationException("The part or catalogue material is no longer available.");
                StandardItem current=node.Properties.Material;
                if(current==null||current.StandardId!=value.Material.StandardId||current.ItemId!=value.Material.ItemId)
                    node.Properties.Material=new StandardItem(value.Material.StandardId,value.Material.ItemId);
            }
        }
    }
    public sealed class Script : ScriptBase
    {
        [ISD.Scripting.Context(typeof(UnconstrainedContext))]
        public static void Main()
        {
            var context=BaseContext as UnconstrainedContext;
            if(context==null){MessageBox.Show("Run this script inside HiCAD.","Bulk Attribute Editor");return;}
            SystemCallbacks.Call(delegate
            {
                try
                {
                    InitContext(context);
                    foreach(Form open in Application.OpenForms)if(open.Name==EditorPanel.PanelName){open.Show();open.BringToFront();return;}
                    var catalog=new MaterialCatalog();var form=new EditorPanel();
                    form.FindRequested+=delegate {Queue(context,form,delegate {Find(context,form,catalog);});};
                    form.ApplyRequested+=delegate {Queue(context,form,delegate {Apply(context,form,catalog);});};
                    form.BrowseRequested+=delegate {Queue(context,form,delegate {Browse(form,catalog);});};
                    form.SelectionRequested+=delegate {QueueSelection(context,form);};
                    try {form.LoadMaterials(catalog.LoadAluminium());}
                    catch(Exception error){form.SetStatus("Aluminium list unavailable: "+error.Message+" Use Browse Catalogue, or change Position Text.",true);}
                    form.Show();
                }
                catch(Exception error){MessageBox.Show(error.Message,"Bulk Attribute Editor",MessageBoxButtons.OK,MessageBoxIcon.Error);}
                finally {DisposeContext();}
            });
        }
        private static void Queue(UnconstrainedContext context,EditorPanel form,Action action)
        {
            if(form.IsDisposed||form.Busy)return;form.SetBusy(true);
            SystemCallbacks.Call(delegate
            {
                try {InitContext(context);if(!form.IsDisposed)action();}
                catch(Exception error){if(!form.IsDisposed)form.ClearOnError(error.Message);}
                finally {if(!form.IsDisposed)form.SetBusy(false);DisposeContext();}
            });
        }
        private static void QueueSelection(UnconstrainedContext context,EditorPanel form)
        {
            if(form.IsDisposed||form.SelectionUpdatePending)return;form.SelectionUpdatePending=true;
            SystemCallbacks.Call(delegate
            {
                try {InitContext(context);if(!form.IsDisposed&&form.Plan!=null&&!form.Busy)SyncSelection(context,form);}
                catch(Exception error){if(!form.IsDisposed)form.SetStatus("Selection preview unavailable: "+error.Message,true);}
                finally {form.SelectionUpdatePending=false;DisposeContext();}
            });
        }
        private static void SyncSelection(UnconstrainedContext context,EditorPanel form)
        {
            Scene scene=form.SourceScene as Scene;
            if(scene==null||!scene.Valid||!scene.Active)throw new InvalidOperationException("Activate the source drawing and search again.");
            if(Selection.IsSelecting)throw new InvalidOperationException("Finish the active HiCAD command first.");
            // An empty search must not erase the user's selection or saved assembly scope.
            if(form.Plan==null||form.Plan.Matches.Count==0)return;
            var nodes=new List<Node>();
            foreach(string uid in form.HighlightedIds())
            {Node node=scene.NodeByUID(uid);if(node==null||!node.Exists)throw new InvalidOperationException("A matching part is unavailable.");nodes.Add(node);}
            scene.SelectedNodes=nodes;context.EnforceBrowserUpdate();context.RedrawScreen();
            form.Scope.RecordPreview(scene.SelectedNodes.Select(p=>p.UID),scene.ActiveNode==null?null:scene.ActiveNode.UID);
        }
        private static void Find(UnconstrainedContext context,EditorPanel form,MaterialCatalog catalog)
        {
            Scene scene=context.ActiveScene;
            if(scene==null||!scene.Valid)throw new InvalidOperationException("Open a drawing first.");
            if(Selection.IsSelecting)throw new InvalidOperationException("Finish the active HiCAD command before searching.");
            var previousScopeScene=form.ScopeScene as Scene;
            if(previousScopeScene==null||!previousScopeScene.Valid||!previousScopeScene.Active)form.Scope.Reset();
            form.ScopeScene=scene;
            List<string> roots=null;
            if(form.SelectedOnly.Checked)
                roots=form.Scope.Resolve(scene.SelectedNodes.Select(p=>p.UID),scene.ActiveNode==null?null:scene.ActiveNode.UID);
            else form.Scope.Reset();
            var before=new NativeHost(scene,catalog).Capture();
            var scope=roots==null?null:SelectionScope.Expand(before,roots);
            var plan=PreviewPlan.Create(before,form.SelectedSearch,form.FindText.Text,scope);
            form.ShowPlan(plan,scene);SyncSelection(context,form);
            if(scope!=null)form.SetStatus((plan.Matches.Count==0?"No exact matches. Selection preserved. ":
                "Review checked rows; same values are skipped. ")+"Scope: "+roots.Count+" selected / active root(s), including descendants ("+scope.Count+" nodes).",false);
        }
        private static void Browse(EditorPanel form,MaterialCatalog catalog)
        {
            StandardItem previous=null;
            try {var target=form.ReadTarget();if(target.Material!=null)previous=new StandardItem(target.Material.StandardId,target.Material.ItemId);}catch{}
            form.Hide();StandardItem selected;
            try {selected=StandardSelectionDialog.SelectMaterial(previous);}
            finally {form.Show();form.BringToFront();}
            if(selected==null)return;
            var key=new MaterialKey(selected.StandardId,selected.ItemId);
            if(!catalog.Available(key))throw new InvalidOperationException("The selected material is unavailable.");
            form.AddAndSelectMaterial(new MaterialChoice {Key=key,Label=catalog.Describe(key)});
        }
        private static void Apply(UnconstrainedContext context,EditorPanel form,MaterialCatalog catalog)
        {
            var plan=form.Plan;var scene=form.SourceScene as Scene;
            if(plan==null||scene==null)throw new InvalidOperationException("Run Find & Select first.");
            if(Selection.IsSelecting)throw new InvalidOperationException("Finish the active HiCAD command before applying changes.");
            context.CheckPermission(ContextPermissions.ModifyNode);
            plan.Target=form.ReadTarget();FrozenBatch batch=plan.Freeze();var host=new NativeHost(scene,catalog);
            batch.Verify(host.Capture(),false);
            if(batch.Target.Field==ChangeField.Material&&!catalog.Available(batch.Target.Material))throw new InvalidOperationException("Choose an available catalogue material.");
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"HiCADTools\BulkAttributeEditor\Reports");
            Directory.CreateDirectory(folder);
            string report=Path.Combine(folder,"Batch_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff",CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N").Substring(0,6)+".txt");
            File.WriteAllText(report,Describe(plan,batch,scene.Name),new UTF8Encoding(true));
            BatchResult result=BatchRunner.Run(batch,host);
            int followers=batch.MaterialFollowers().Count;
            string outcome=result.Completed?"Updated "+batch.Targets.Count+" checked part(s). "+(followers>0?followers+" owned sheet component(s) followed their sheet. ":"")+"Position numbers retained."+
                (result.NumberReviews.Count>0?" "+result.NumberReviews.Count+" marked for review by HiCAD.":""):
                "Batch stopped. "+(result.RollbackVerified?"Original values restored and verified. ":"")+result.Error;
            if(!result.Completed&&result.RollbackAttempted&&!result.RollbackVerified)outcome+=" Rollback could not be verified. Review the drawing.";
            try
            {
                var details=new StringBuilder("\r\nRESULT\r\n"+outcome+"\r\nProcessed rows: "+result.Written+"\r\nRollback verified: "+result.RollbackVerified+"\r\n");
                details.AppendLine("POSITION NUMBER REVIEW MARKERS (number retained, no renumbering or forced validation):");
                foreach(var review in result.NumberReviews)details.AppendLine(review.Uid+" | "+review.Name+" | Number: "+review.Number+" | Raw API value: "+review.RawNumber);
                details.AppendLine("POST-ATTEMPT MISMATCHES BEFORE ROLLBACK (maximum 200):");
                foreach(var diff in result.Differences)details.AppendLine(diff.Scope+" | "+diff.Message());
                File.AppendAllText(report,details.ToString(),new UTF8Encoding(true));
            }
            catch {outcome+=" Final report update failed.";}
            try {context.EnforceBrowserUpdate();context.RedrawScreen();}catch{}
            form.Finish(batch,result,outcome);form.SetStatus(outcome+" Report: "+Path.GetFileName(report),!result.Completed);
        }
        private static string Describe(PreviewPlan plan,FrozenBatch batch,string drawing)
        {
            var text=new StringBuilder();text.AppendLine("BULK ATTRIBUTE EDITOR — BEFORE SNAPSHOT");
            text.AppendLine("Drawing: "+drawing);text.AppendLine("Search: "+plan.SearchField+" = "+plan.Find);
            text.AppendLine("Change: "+batch.Target.Field+" = "+batch.Target.Label+(batch.Target.Material==null?"":" ["+batch.Target.Material+"]"));
            text.AppendLine("Checked targets: "+String.Join(", ",batch.Targets));
            text.AppendLine("Manually excluded: "+String.Join(", ",plan.Excluded));
            text.AppendLine("Owned sheet components expected to follow their checked main sheet (no direct writes):");
            foreach(var follower in batch.MaterialFollowers())text.AppendLine("SHEET COMPONENT | "+follower.Key+" | Main sheet: "+follower.Value+" | Material -> "+batch.Target.Material);
            foreach(var row in plan.Rows())text.AppendLine("MATCH | "+row.Part.Uid+" | "+row.State+" | "+row.Current+" -> "+row.New);
            text.AppendLine("UID | Name | Sachnummer | Pos.no. | Position text | Material ID | Material label | Parent | Kind | BOM relevant | BOM state | Sheet role | Sheet owner");
            foreach(var p in batch.Before)text.AppendLine(String.Join(" | ",new[]{p.Uid,p.Name,p.Sachnummer,p.Number.ToString(CultureInfo.InvariantCulture),p.PositionText,p.Material.ToString(),p.MaterialLabel,p.ParentUid,p.Kind,p.Relevant.ToString(),p.BomState,p.SheetRole.ToString(),p.SheetOwnerUid}));
            return text.ToString();
        }
    }
}
