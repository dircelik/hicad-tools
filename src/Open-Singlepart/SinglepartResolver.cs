using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public static class SinglepartResolver
{
    public static int PositionNumberIdentity(int rawNumber)
    {
        if(rawNumber==0)throw new ArgumentException("The part has no position number.");
        if(rawNumber==Int32.MinValue)throw new ArgumentOutOfRangeException("rawNumber","The position number is outside the supported range.");
        // A negative API value marks a modified part. Only the file lookup uses its magnitude.
        return Math.Abs(rawNumber);
    }
    private static string NormalizePrefix(string value)
    {
        var result=new StringBuilder();
        foreach(char c in (value??"").Normalize(NormalizationForm.FormC))
            if(!char.IsWhiteSpace(c))result.Append(c);
        return result.ToString();
    }
    public static List<string> FindMatches(IEnumerable<string> files,string positionText,int positionNumber)
    {
        positionNumber=PositionNumberIdentity(positionNumber);
        string prefix=NormalizePrefix(positionText);
        if(prefix.Length==0)throw new ArgumentException("Position text is empty. Fill in Positionstext before running the script.");
        var matches=new List<string>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string file in files)
        {
            if(!string.Equals(Path.GetExtension(file),".sza",StringComparison.OrdinalIgnoreCase))continue;
            Match match=Regex.Match(Path.GetFileNameWithoutExtension(file),@"^(?<prefix>.+?)\s+(?<number>[0-9]+)$");
            int number;
            if(!match.Success||!int.TryParse(match.Groups["number"].Value,NumberStyles.None,CultureInfo.InvariantCulture,out number))continue;
            if(number!=positionNumber||!string.Equals(NormalizePrefix(match.Groups["prefix"].Value),prefix,StringComparison.OrdinalIgnoreCase))continue;
            if(seen.Add(file))matches.Add(file);
        }
        matches.Sort(StringComparer.OrdinalIgnoreCase);
        return matches;
    }
    public static bool SameFullPath(string a,string b)
    {
        // A bare scene name cannot reliably identify which directory it came from.
        if(string.IsNullOrEmpty(a)||string.IsNullOrEmpty(b)||!Path.IsPathRooted(a)||!Path.IsPathRooted(b))return false;
        try {return string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);}
        catch(ArgumentException) {return false;}
        catch(NotSupportedException) {return false;}
        catch(PathTooLongException) {return false;}
    }
}
