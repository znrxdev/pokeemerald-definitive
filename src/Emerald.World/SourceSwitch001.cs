using System.Text.RegularExpressions;
namespace Emerald.World;
/// <summary>Bounded expansion of the original switch/case macros, preserving scratch variable and Compare side effects.</summary>
internal static class SourceSwitch001
{
 internal static void Verify(string root)
 {
  string text=File.ReadAllText(Path.Combine(root,"asm/macros/event.inc"));
  foreach(var pair in new[]{("switch",@"var:req",@"copyvar VAR_0x8000, \var"),("case",@"condition:req, dest:req",@"compare VAR_0x8000, \condition goto_if_eq \dest")})
  {
   var m=Regex.Match(text,@"(?ms)^\s*\.macro "+pair.Item1+@" "+Regex.Escape(pair.Item2)+@"\s*\n(?<body>.*?)^\s*\.endm");
   if(!m.Success||Regex.Replace(m.Groups["body"].Value.Trim(),@"\s+"," ")!=pair.Item3)throw new NotSupportedException("Source switch/case macro changed.");
  }
 }
}
