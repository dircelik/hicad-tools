using System;
using System.IO;
using System.Text;
using System.Xml;

namespace OpenSinglepartRibbonV3
{
    public sealed class FolderSettings
    {
        public readonly string FileName;
        public FolderSettings(string fileName) { FileName = fileName; }
        public static FolderSettings ForCurrentUser()
        {
            return new FolderSettings(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"HiCADTools\OpenSeparateDrawing\settings.xml"));
        }
        public string Load()
        {
            if (!File.Exists(FileName)) return String.Empty;
            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(FileName, options)) document.Load(reader);
            var folder = document.SelectSingleNode("/OpenSeparateDrawing/Folder");
            return folder == null ? String.Empty : folder.InnerText;
        }
        public static string ValidateFolder(string folder)
        {
            if (String.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder))
                throw new ArgumentException("Choose a full folder path.");
            string fullPath = Path.GetFullPath(folder);
            if (!Directory.Exists(fullPath)) throw new DirectoryNotFoundException("The selected folder is unavailable.");
            return fullPath;
        }
        public string Save(string folder)
        {
            string fullPath = ValidateFolder(folder);
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            string temporary = FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var options = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                using (var writer = XmlWriter.Create(temporary, options))
                {
                    writer.WriteStartElement("OpenSeparateDrawing");
                    writer.WriteAttributeString("version", "1");
                    writer.WriteElementString("Folder", fullPath);
                    writer.WriteEndElement();
                }
                if (File.Exists(FileName)) File.Replace(temporary, FileName, null);
                else File.Move(temporary, FileName);
                return fullPath;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
