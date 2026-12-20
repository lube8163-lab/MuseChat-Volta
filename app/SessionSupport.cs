// Derived from DenseChat, see LICENSE-DenseChat.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DenseChat {


internal sealed partial class Session {
    public static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=8388608};
    public static readonly Stopwatch Life=Stopwatch.StartNew();
    public static double Now {get{return Life.Elapsed.TotalMilliseconds;}}
    IntPtr job;
    readonly object gate=new object();
    [DllImport("kernel32",SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr attr,string name);
    [DllImport("kernel32",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr j,IntPtr p);
    [DllImport("kernel32",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr j,int t,byte[] b,int n);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr p,ref int s,bool sort,int family,int kind,uint reserved);
    static bool OwnPort(int port,int pid){
        int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0);
        if(size<=0)return false;
        IntPtr buf=Marshal.AllocHGlobal(size);
        try{
            if(GetExtendedTcpTable(buf,ref size,false,2,3,0)!=0)return false;
            int count=Marshal.ReadInt32(buf);
            for(int j=0;j<count;j++){
                int i=4+24*j;
                if(Marshal.ReadInt32(buf,i+4)==0x0100007F && 256*Marshal.ReadByte(buf,i+8)+Marshal.ReadByte(buf,i+9)==port && Marshal.ReadInt32(buf,i+20)==pid)return true;
            }
            return false;
        }finally{Marshal.FreeHGlobal(buf);}
    }
    public static void Capacity(int n,int requested,int ctx){
        if(requested<=0||n<1||(long)n+requested>ctx)
            throw new InvalidOperationException(string.Format("枠が足りません。履歴を含む入力 {0:N0} ＋ 思考・回答 {1:N0} で {2:N0} 必要です（現在 {3:N0}）。自動で削除しません。",n,requested,(long)n+requested,ctx));
    }
    bool NoKey(){
        try{using(var r=Open("/tokenize",new {content="ok"},3000,false)){return true;}}
        catch(WebException e){
            using(var r=e.Response as HttpWebResponse){
                if(r!=null && r.StatusCode==HttpStatusCode.Unauthorized)return false;
                throw;
            }
        }
    }
    HttpWebResponse Open(string route,object body,int timeout,bool auth=true){
        var req=(HttpWebRequest)WebRequest.Create(host+route);req.Proxy=null;req.AllowAutoRedirect=false;
        req.Timeout=timeout;req.ReadWriteTimeout=timeout;req.ServicePoint.Expect100Continue=false;
        if(auth)req.Headers["Authorization"]="Bearer "+key;
        if(body!=null){
            req.Method="POST";req.ContentType="application/json";
            byte[] b=Encoding.UTF8.GetBytes(Json.Serialize(body));req.ContentLength=b.Length;
            using(var stream=req.GetRequestStream())stream.Write(b,0,b.Length);
        }
        return (HttpWebResponse)req.GetResponse();
    }
    Map Call(string route,object body){
        using(var r=Open(route,body,30000))
        using(var s=new StreamReader(r.GetResponseStream(),Encoding.UTF8))return Json.Deserialize<Map>(s.ReadToEnd());
    }
}
}
