using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.ComponentModel;
using System.Threading;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DenseChat {
internal sealed class Answer {
    public string text="",reason="";
    public int used,output,bodyCount;
    public double speed,first,elapsed;
    public string effort="low";
    public int cached,draft,accepted;
    public double promptMs,prefill;
    public int strength,reasoningChars,limit;
    public bool direct;
}
internal sealed partial class Session : IDisposable {
    internal const int DefaultContext=114688;
    internal readonly int Context;
    internal Session(int context=DefaultContext) {
        if(context<8192 || context%256!=0)throw new ArgumentOutOfRangeException("context");
        Context=context;
    }
    // Zero selects the whole space left after rendering and tokenizing this turn.
    internal static int OutputBudget(int count,int manual,int context) {
        if(count<1 || manual<0)throw new ArgumentOutOfRangeException();
        if(count>=context)throw new InvalidOperationException("履歴と今回の入力で "+count.ToString("N0")+" トークンあります。会話の上限は "+context.ToString("N0")+" です。入力を短くするか、新しいチャットで送信してください。履歴は削除していません。");
        int available=context-count;
        return manual==0 ? available : Math.Min(available,manual);
    }
    internal Action<string> LogLine {get;set;}
#if BENCHMARK
    internal bool Official;
#endif
    string host,key,mode;
    EventWaitHandle selection;
    internal volatile int samplerSelection=-1,proposalSelection=-1;
    internal void SelectProfile(string requested) {
        if(!Reusable(requested))throw new ArgumentException("不明な生成方式です。");
        if(!Loaded||mode==requested)return;
        if(selection==null||!(requested=="precise"?selection.Reset():selection.Set()))
            throw new IOException("生成方式を切り替えられませんでした。");
        mode=requested;
        ClearReuse();
    }
    // Reuse exactly one slot, only for a continuation of the last successful request.
    // The server compares tokens against the full template and keeps only a matching prefix.
    static bool Reusable(string m){return m=="precise"||m=="bundle";}
    object previousThread;
    int previousCount;
    string previousEffort;
    internal void ClearReuse(){previousThread=null;previousCount=0;previousEffort=null;}
    Process server;
    FileStream lease;
    volatile bool gpu,target,draft;
    internal bool Loaded {get{return server!=null && !server.HasExited && target && draft;}}
    internal int PID {get{return server==null?0:server.Id;}}
    internal void Abort(){
        lock(gate) if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}
    }
    public void Dispose(){
        lock(gate){
            Abort();
            if(server!=null){
                try{if(!server.HasExited)server.Kill();server.WaitForExit(8000);}catch(InvalidOperationException){}
                server.Dispose();server=null;
            }
            if(selection!=null){selection.Dispose();selection=null;}
            samplerSelection=proposalSelection=-1;
            if(lease!=null){lease.Dispose();lease=null;}
            ClearReuse();key=null;gpu=target=draft=false;
        }
    }
    void Listen(object s,DataReceivedEventArgs e){
        string line=e.Data;
        if(line==null)return;
        LogLine?.Invoke(line);
        if(line.Contains("MUSE_SWITCH sampling "))samplerSelection=line.TrimEnd().EndsWith("1")?1:0;
        if(line.Contains("MUSE_SWITCH speculative "))proposalSelection=line.TrimEnd().EndsWith("1")?1:0;
        if(line.IndexOf("V100",StringComparison.OrdinalIgnoreCase)>=0)gpu=true;
        if(line.Contains("offloaded 53/53"))target=true;
        if(line.Contains("offloaded 6/6"))draft=true;
    }
    internal void Ensure(string requested,Action<string> progress,CancellationToken ct){
        if(!Reusable(requested))throw new ArgumentException("不明な生成方式です。");
        if(Loaded){SelectProfile(requested);return;}
        Dispose();
        try{
            string main=ModelPath("MUSE_BASE_FILE",MainName,15686273440L);
            string small=
#if BENCHMARK
                Official?ModelPath("MUSE_OFFICIAL_DRAFT","dflash-Muse-Glimmer-1.5-30B-INT4-Q4_K.gguf",1883980192L):
#endif
                ModelPath("MUSE_DRAFT_FILE",DraftName,2177221120L);
            string Cuda=CudaBin();
            string Device=FindGpu();
            string state=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MuseChatVolta");
            Directory.CreateDirectory(state);
            try{lease=new FileStream(Path.Combine(state,Device+".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){throw new IOException("ほかの MuseChat Volta がこの GPU を使用中です。");}
            mode=requested;
            string wd=Path.Combine(Home,"runtime");
            string exe=Path.Combine(wd,"llama-server.exe");
            if(!File.Exists(exe))throw new IOException("runtime フォルダーに専用エンジンが見つかりません。ZIP 全体を展開してください。");
            progress("V100 にモデルを読み込んでいます…");
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            byte[] secret=new byte[32];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(secret);
            key=BitConverter.ToString(secret).Replace("-","");
            host="http://127.0.0.1:"+port;
            const int width=15;
            string args="-m \""+main+"\" -md \""+small+"\" --offline --no-ui --no-slots --threads-http 2 --host 127.0.0.1 --port "+port+
                " --alias muse-glimmer-1.5-30b --device CUDA0 -ngl all -ngld 999 --fit off -c "+Context+" -np 1 -b 2560 -ub 2560 -t 4 -tb 4 -fa on -ctk f16 -ctv f16 -lm none"+
                " --warmup --perf --cache-ram 0"+(Reusable(mode)?" --swa-full":" --no-cache-prompt")+
                " --no-context-shift --jinja --reasoning auto --reasoning-format deepseek --spec-type draft-dflash"+
                " --spec-draft-n-max "+width+" --spec-draft-p-min 0 --spec-draft-sampling probabilistic --ctx-checkpoints 0 -lv 4";
            var psi=new ProcessStartInfo(exe,args){WorkingDirectory=wd,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            var env=psi.EnvironmentVariables;
            foreach(var k in env.Keys.Cast<string>().ToArray())
                if(new[]{"MUSE_","DENSE_","LLAMA_","GGML_","HF_","CUDA_","OMP_","KMP_"}.Any(prefix=>k.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))env.Remove(k);
            env["PATH"]=wd+";"+Cuda+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            env["CUDA_VISIBLE_DEVICES"]=Device;env["CUDA_DEVICE_ORDER"]="PCI_BUS_ID";env["LLAMA_API_KEY"]=key;
            env.Remove("MUSE_PLAN");env.Remove("MUSE_VOLTA_VERIFY");
            env["MUSE_VOLTA_VERIFY"]="2";env["MUSE_CORE"]="3";env["MUSE_TREE"]="2";env["MUSE_JA"]="1";
            env["MUSE_ROUTE"]="1";env["MUSE_NEXT"]="main";env["MUSE_PACE"]="main";
            env["MUSE_STRATEGY"]="copy-span-sharp-policy-compact-phase";
            var flagName=@"Local\MuseChat-"+Guid.NewGuid().ToString("N");
            bool created;
            selection=new EventWaitHandle(requested!="precise",EventResetMode.ManualReset,flagName,out created);
            if(!created)throw new IOException("切り替えの初期化に失敗しました。");
            env["MUSE_SELECTION_EVENT"]=flagName;
            env["MUSE_FLEX"]="1";env["MUSE_FLOW"]="fresh-stripe-guard-wide-budget-words-cycle-refit";

            lock(gate){
                ct.ThrowIfCancellationRequested();
                job=CreateJobObject(IntPtr.Zero,null);
                var limits=new byte[144];limits[17]=0x20;
                if(job==IntPtr.Zero || !SetInformationJobObject(job,9,limits,limits.Length))throw new Win32Exception();
                server=new Process{StartInfo=psi};
                server.ErrorDataReceived+=Listen;server.OutputDataReceived+=Listen;
                try{server.Start();}catch{server.Dispose();server=null;throw;}
                if(!AssignProcessToJobObject(job,server.Handle))throw new Win32Exception();
                server.BeginOutputReadLine();server.BeginErrorReadLine();
            }
            double started=Now;
            while(Now-started<300000){
                ct.ThrowIfCancellationRequested();
                if(server.HasExited)throw new IOException("エンジンが終了しました。V100 の空き容量と CUDA を確認してください。終了コード "+server.ExitCode);
                if(OwnPort(port,server.Id)){
                    try{
                        using(var r=Open("/health",null,1700)){
                            if(r.StatusCode==HttpStatusCode.OK && gpu && target && draft){
                                if(NoKey())throw new IOException("ローカル接続の認証を確認できませんでした。");
                                return;
                            }
                        }
                    }catch(WebException e){if(e.Response!=null)e.Response.Dispose();}
                }
                Thread.Sleep(90);
            }
            throw new TimeoutException("本体と草稿を V100 に配置できませんでした。");
        }catch{Dispose();throw;}
    }
    internal void Chat(object thread,List<Map> history, string input, int limit,string requested,string effort,int seed, Answer a,Action<string> progress,Action<string> add,CancellationToken ct){
        if(!new[]{"low","medium","high","xhigh","direct"}.Contains(effort))throw new ArgumentException("不明な推論強度です。");
        a.effort=effort;
        a.direct=effort=="direct";
        // The native template maps "none" to its highest effort. Continue a fixed
        // final response instead. Refuse to start if the model prompt format changes.
        string nativeEffort=a.direct?"low":effort;
        Ensure(requested,progress,ct);
        ct.ThrowIfCancellationRequested();
        bool reuse=Reusable(requested) && thread!=null && ReferenceEquals(thread,previousThread) &&
            history.Count>0 && history.Count==previousCount && effort==previousEffort;
        progress("会話の長さを確認しています…");
        var messages=new List<Map>(history);
        messages.Add(new Map{{"role","user"},{"content",input}});
        var request=new Map {{"model","muse-glimmer-1.5-30b"},{"messages",messages},
            {"temperature",1.0},{"top_p",0.95},{"top_k",64},{"cache_prompt",reuse},{"stream",true},
            {"stream_options",new{include_usage=true}},{"reasoning_effort",nativeEffort},{"chat_template_kwargs",new{reasoning_effort=nativeEffort}}};
        if(a.direct){
            messages.Add(new Map{{"role","assistant"},{"content",""},{"reasoning_content","Ready to answer. Give only the final response, in the language of the user."}});
            request["continue_final_message"]="content";
            request["add_generation_prompt"]=false;
        }
        if(seed>0)request["seed"]=seed;
        try {
            var prompt=(string)Call("/apply-template",request)["prompt"];
            int headerEnd=prompt.IndexOf("<|eot|>",StringComparison.Ordinal);
            string header=headerEnd<0?"":prompt.Substring(0,headerEnd);
            int strength=nativeEffort=="low"?8:nativeEffort=="medium"?32:nativeEffort=="high"?256:512;
            if(!header.Contains("Reasoning strength: "+strength+"."))throw new IOException("モデルの推論強度を確認できませんでした。");
            const string directSuffix="<|start|>assistant to=self<|message|>Ready to answer. Give only the final response, in the language of the user.<|eom|><|start|>assistant to=user<|message|>";
            if(a.direct&&!prompt.EndsWith(directSuffix,StringComparison.Ordinal))
                throw new IOException("本文の開始位置を確認できませんでした。推論強度を切り替えてください。");
            a.strength=strength;
            var ids=(System.Collections.IList)Call("/tokenize",new{content=prompt,add_special=true,parse_special=true})["tokens"];
            a.used=ids.Count;
            a.limit=OutputBudget(a.used,limit,Context);
            request["max_tokens"]=a.limit;
            ct.ThrowIfCancellationRequested();
            progress("入力 "+a.used.ToString("N0")+" ・ 思考と回答は最大 "+a.limit.ToString("N0")+" トークン");
            double start=Now;
            bool reasoning=false,done=false;
            ClearReuse();
            using(var r=Open("/v1/chat/completions",request,a.used>32768 ? 900000 : 240000))
            using(var sr=new StreamReader(r.GetResponseStream(),Encoding.UTF8)){
                string line;
                while((line=sr.ReadLine())!=null){
                    ct.ThrowIfCancellationRequested();
                    if(line=="data: [DONE]"){done=true;break;}
                    if(!line.StartsWith("data: "))continue;
                    var ev=Json.Deserialize<Map>(line.Substring(6));
                    if(ev.ContainsKey("error"))throw new IOException("生成中にエンジンがエラーを返しました。");
                    if(ev.TryGetValue("timings",out object t) && t is Map tm){
                        if(tm.ContainsKey("predicted_per_second"))a.speed=Convert.ToDouble(tm["predicted_per_second"]);
                        if(tm.ContainsKey("predicted_n"))a.output=Convert.ToInt32(tm["predicted_n"]);
                        if(tm.ContainsKey("cache_n"))a.cached=Convert.ToInt32(tm["cache_n"]);
                        if(tm.ContainsKey("draft_n"))a.draft=Convert.ToInt32(tm["draft_n"]);
                        if(tm.ContainsKey("draft_n_accepted"))a.accepted=Convert.ToInt32(tm["draft_n_accepted"]);
                        if(tm.ContainsKey("prompt_per_second"))a.prefill=Convert.ToDouble(tm["prompt_per_second"]);if(tm.ContainsKey("prompt_ms"))a.promptMs=Convert.ToDouble(tm["prompt_ms"]);
                    }
                    if(ev.TryGetValue("usage",out object u) && u is Map um){
                        a.output=Convert.ToInt32(um["completion_tokens"]);a.used=Convert.ToInt32(um["prompt_tokens"]);
                    }
                    if(!ev.TryGetValue("choices",out object choices) || !(choices is System.Collections.IList cs))continue;
                    foreach(Map it in cs){
                        if(it.TryGetValue("finish_reason",out object f) && f is string)a.reason=(string)f;
                        if(!it.TryGetValue("delta",out object v) || !(v is Map delta))continue;
                        if((delta.TryGetValue("reasoning_content",out object thought)||delta.TryGetValue("reasoning",out thought)) && thought is string part)
                            a.reasoningChars+=part.Length;
                        if(!reasoning && (delta.ContainsKey("reasoning_content")||delta.ContainsKey("reasoning"))){
                            reasoning=true;progress("考えています…");
                        }
                        if(!delta.TryGetValue("content",out object val) || !(val is string text) || text.Length==0)continue;
                        if(a.first==0 && !string.IsNullOrWhiteSpace(text)){a.first=(Now-start)/1000;progress("回答を生成しています…");}
                        a.text+=text;
                        add(text);
                    }
                }
            }
            a.elapsed=(Now-start)/1000;
            if(!done)throw new IOException("ストリームが途中で終了しました。");
            if(a.direct && a.reasoningChars!=0)throw new IOException("本文からの生成を確認できませんでした。");
            if(a.direct && !ct.IsCancellationRequested){
                var returned=(System.Collections.IList)Call("/tokenize",new{content=a.text,add_special=false,parse_special=false})["tokens"];
                a.bodyCount=returned.Count;
                if(a.output-a.bodyCount>Math.Max(8,a.output/32)){
                    ClearReuse();
                    throw new IOException("Off の回答が最後まで届きませんでした。会話には追加していません。再送信するか Low に切り替えてください。");
                }
            }
            if(!reuse && a.cached!=0)throw new IOException("新しい会話で入力の再利用が検出されました。");
            if(!string.IsNullOrWhiteSpace(a.text)&&!ct.IsCancellationRequested){
                previousThread=thread;previousCount=history.Count+2;previousEffort=effort;
            }
        } catch(WebException ex){
            var response=ex.Response as HttpWebResponse;
            if(response!=null){using(response)throw new IOException("エンジンに送信できませんでした。HTTP "+(int)response.StatusCode+"。入力の長さを確認してください。");}
            throw;
        }
    }
}
}
