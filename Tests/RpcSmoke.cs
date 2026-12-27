using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;

class RpcSmoke {
    static JavaScriptSerializer json=new JavaScriptSerializer();
    static Dictionary<string,object> Read(Stream s,int op){
        var input=new BinaryReader(s);
        if(input.ReadInt32()!=op)throw new Exception("opcode");
        return (Dictionary<string,object>)json.DeserializeObject(Encoding.UTF8.GetString(input.ReadBytes(input.ReadInt32())));
    }
    static void Write(Stream s,int op,object data){
        var payload=Encoding.UTF8.GetBytes(json.Serialize(data));
        var output=new BinaryWriter(s);
        output.Write(op);output.Write(payload.Length);output.Write(payload);output.Flush();
    }
    static void Main(){
        const string id="123456789012345678";
        if(DiscordPresence.Valid("abc") || DiscordPresence.Valid("00000000000000000") || DiscordPresence.Valid("18446744073709551616"))
            throw new Exception("accepted bad ID");
        string prefix="PrismTest-"+Guid.NewGuid().ToString("N");
        using(var pipe=new NamedPipeServerStream(prefix+"0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192)){
            using(var client=new DiscordPresence(id,"Test_Name",42,TimeSpan.FromMinutes(5),"9.8.7",prefix)){
                var c=pipe.BeginWaitForConnection(null,null);
                if(!c.AsyncWaitHandle.WaitOne(3000))throw new Exception("no connection");
                pipe.EndWaitForConnection(c);
                if((string)Read(pipe,0)["client_id"]!=id)throw new Exception("handshake");
                Write(pipe,3,new {ping=7});
                if((int)Read(pipe,4)["ping"]!=7)throw new Exception("pong");
                Write(pipe,1,new {evt="READY"});
                var req=Read(pipe,1);
                var activity=(Dictionary<string,object>)((Dictionary<string,object>)req["args"])["activity"];
                if((string)req["cmd"]!="SET_ACTIVITY" || !activity.ContainsKey("timestamps") || activity.Count!=4)throw new Exception("bad activity");
                var timestamps=(Dictionary<string,object>)activity["timestamps"];
                double age=(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds-Convert.ToInt64(timestamps["start"]);
                if((string)activity["details"]!="Nickname: Test_Name" || (string)activity["state"]!="Version: Beta · Build: 9.8.7"
                    || age<299 || age>315)throw new Exception("wrong player, build or playtime");
                Write(pipe,1,new {cmd="SET_ACTIVITY",nonce=req["nonce"]});
                if(!System.Threading.SpinWait.SpinUntil(()=>client.Status=="Discord подтвердил статус",2000))throw new Exception(client.Status);
            }
            if(((Dictionary<string,object>)Read(pipe,1)["args"])["activity"]!=null)throw new Exception("not cleared");
        }
        Console.WriteLine("Local IPC: ID validation, handshake, pong, presence acknowledgement and clear OK");
    }
}
