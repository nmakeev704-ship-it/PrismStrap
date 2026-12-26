using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Collections.Generic;

class Launcher {
    static Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static byte[] Verified(string path){
        string expected;
        if(!hashes.TryGetValue(path,out expected))throw new InvalidDataException("Нет в списке сборки");
        var bytes=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,path));
        using(var sha=SHA256.Create()){
            if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=expected)
                throw new InvalidDataException("SHA-256 не совпадает. Пересоберите проект.");
        }
        return bytes;
    }
    static bool Updating(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        var flag=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PrismStrap","auto-update.txt");
        if(!File.Exists(flag)||File.ReadAllText(flag)!=root)return false;
        var project=Path.GetFullPath(Path.Combine(root,".."));
        var script=Path.Combine(project,"Update.ps1");
        if(!File.Exists(script))return false;
        var stamp=File.GetLastWriteTimeUtc(Path.Combine(root,"PrismStrap.exe"));
        foreach(var name in new[]{"src","Assets","Modules","Build.ps1","Update.ps1"}){
            var path=Path.Combine(project,name);
            foreach(var file in Directory.Exists(path)?Directory.GetFiles(path):new[]{path}){
                if(File.GetLastWriteTimeUtc(file)<=stamp)continue;
                var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                    "-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" -ParentId "+System.Diagnostics.Process.GetCurrentProcess().Id);
                info.UseShellExecute=false;info.CreateNoWindow=true;
                System.Diagnostics.Process.Start(info);return true;
            }
        }
        return false;
    }
    [STAThread] static void Main(string[] args){
        bool first;
        using(var mutex=new Mutex(true,@"Local\PrismStrap.Launcher",out first)){
            if(!first){MessageBox.Show("PrismStrap уже запущен. Нажмите RightShift.");return;}
            try{
                if(args.Length==0 && Updating())return;
                using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Hashes"))){
                    string row;
                    while((row=reader.ReadLine())!=null){
                        var fields=row.Split('=');
                        hashes.Add(fields[0],fields[1]);
                    }
                }
                var core=Assembly.Load(Verified("PrismStrap.dll"));
                core.GetType("Prism").GetMethod("Run").Invoke(null,new object[]{new Func<string,byte[]>(Verified)});
            }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"PrismStrap");}
        }
    }
}
