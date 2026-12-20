using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DenseChat {
internal sealed partial class Session {
    internal static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
    internal const string MainName="Muse-Glimmer-1.5-30B-INT4-Q4_K.gguf";
    internal const string DraftName="ja-dflash2.gguf";

    static string ModelPath(string variable,string name,long bytes) {
        string custom=Environment.GetEnvironmentVariable(variable);
        string path=String.IsNullOrWhiteSpace(custom)?Path.Combine(Home,"models",name):Path.GetFullPath(custom);
        if (!File.Exists(path) || new FileInfo(path).Length!=bytes)
            throw new IOException(name+" がないか、サイズが違います。Setup.cmd で取得と照合を行ってください。");
        return path;
    }
    static string CudaBin() {
        foreach(string dir in new []{
            Environment.GetEnvironmentVariable("MUSE_CUDA_BIN"),
            Path.Combine(Environment.GetEnvironmentVariable("CUDA_PATH_V12_9")??"","bin"),
            Path.Combine(Environment.GetEnvironmentVariable("CUDA_PATH")??"","bin"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA GPU Computing Toolkit\CUDA\v12.9\bin")
        }) {
            if (!String.IsNullOrWhiteSpace(dir) && Path.IsPathRooted(dir) &&
                File.Exists(Path.Combine(dir,"cudart64_12.dll")) &&
                File.Exists(Path.Combine(dir,"cublas64_12.dll")) &&
                File.Exists(Path.Combine(dir,"cublasLt64_12.dll"))) return Path.GetFullPath(dir);
        }
        throw new IOException("CUDA 12.9 の実行ライブラリが見つかりません。CUDA Toolkit 12.9 をインストールするか、MUSE_CUDA_BIN に bin の場所を指定してください。");
    }
    static string FindGpu() {
        var tool=Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe");
        if (!File.Exists(tool)) tool=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvidia-smi.exe");
        if (!File.Exists(tool)) throw new IOException("nvidia-smi が見つかりません。NVIDIA ドライバーを確認してください。");
        var psi=new ProcessStartInfo(tool,"--query-gpu=uuid,name,memory.free --format=csv,noheader,nounits") {
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true
        };
        string uuid=null;
        int best=-1;
        var filter=Environment.GetEnvironmentVariable("MUSE_GPU_UUID");
        using(var p=Process.Start(psi)) {
            var result=p.StandardOutput.ReadToEndAsync();
            if(!p.WaitForExit(12000)) {try{p.Kill();}catch{} throw new IOException("GPU の確認がタイムアウトしました。");}
            if(p.ExitCode!=0)throw new IOException("GPU を確認できません。NVIDIA ドライバーを確認してください。");
            foreach(string row in result.Result.Split('\n')) {
                var cols=row.Split(',');
                int mib;
                if(cols.Length!=3 || cols[1].IndexOf("V100",StringComparison.OrdinalIgnoreCase)<0 ||
                    !Int32.TryParse(cols[2].Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out mib)) continue;
                var id=cols[0].Trim();
                if(!String.IsNullOrWhiteSpace(filter) && !String.Equals(id,filter.Trim(),StringComparison.OrdinalIgnoreCase)) continue;
                if(mib>best && id.StartsWith("GPU-",StringComparison.Ordinal)) {best=mib;uuid=id;}
            }
        }
        if(uuid==null)throw new IOException("Tesla V100 が見つかりません。対象は V100 32 GB です。");
        if(best<31300)throw new IOException("V100 の空きメモリが不足しています。現在 "+best.ToString("N0")+" MiB、必要な目安は 31,300 MiB です。ほかの GPU アプリを閉じてください。");
        return uuid;
    }
}
}
