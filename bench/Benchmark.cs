using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace DenseChat {
internal static class Benchmark {
    static int Main(string[] args) {
        if(args.Length!=3 || !new[]{"precise","bundle"}.Contains(args[0]) ||
           !new[]{"direct","low","medium","high","xhigh"}.Contains(args[1]) ||
           !new[]{"official","ja"}.Contains(args[2])) {
            Console.Error.WriteLine("Benchmark.exe precise|bundle direct|low|medium|high|xhigh ja|official");
            return 2;
        }
        try {
            var qs=File.ReadAllLines(Path.Combine(Session.Home,"questions.txt"),Encoding.UTF8);
            var run=String.Join("-",args);
            var resultDir=Path.Combine(Session.Home,"bench-results");
            Directory.CreateDirectory(resultDir);
            var file=Path.Combine(resultDir,run+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".jsonl");
            using(var client=new Session())
            using(var writer=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(false))) {
                client.Official=args[2]=="official";
                client.LogLine=l=>{ if(l.Contains("MUSE_SWITCH") || l.Contains("offloaded") || l.Contains("DFlash using") || l.Contains("error:"))Console.Error.WriteLine(l); };
                double decodeTime=0,elapsed=0;
                int tokens=0,n=0,over=0;
                foreach(var q in qs) {
                    if(String.IsNullOrWhiteSpace(q))continue;
                    var a=new Answer();
                    int seed=392600+n;
                    client.Chat(new object(),new List<Map>(),q,0,args[0],args[1],seed,a,_=>{},_=>{},CancellationToken.None);
                    if(a.cached!=0 || a.output<=1 || a.speed<=0 || a.reason!="stop" || String.IsNullOrWhiteSpace(a.text) ||
                       (a.direct && a.reasoningChars!=0) || a.limit+a.used!=client.Context)
                        throw new ApplicationException("Invalid completion at index "+n);
                    writer.WriteLine(Session.Json.Serialize(new{run,n,q,seed,a}));
                    writer.Flush();
                    n++;
                    tokens+=a.output;
                    elapsed+=a.elapsed;
                    decodeTime+=(a.output-1)/a.speed;
                    if(a.speed>100)over++;
                    Console.WriteLine("{0} {1} {2} tokens, {3:F2} tok/s, first {4:F2}s, total {5:F2}s",run,n,a.output,a.speed,a.first,a.elapsed);
                }
                Console.WriteLine("n={0} decode={1:F2} incl_input={2:F2} above100={3}",n,(tokens-n)/decodeTime,tokens/elapsed,over);
            }
            return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
    }
}
}
