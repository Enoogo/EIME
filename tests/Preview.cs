using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
namespace Eime {
sealed partial class Studio {
    async Task<object> Shot(string name) {
        if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^[a-z-]+$"))throw new Exception("invalid name");
        string dir=Path.GetFullPath(Path.Combine(home,"..","..","Pictures"));
        Directory.CreateDirectory(dir);
        using(var s=File.Create(Path.Combine(dir,name+".png")))
            await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,s);
        Console.WriteLine(name);return true;
    }
    async void PreviewReady(object sender,CoreWebView2NavigationCompletedEventArgs args) {
        try {
            await Task.Delay(550);
            await view.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Path.Combine(home,"preview.js")));
        }catch(Exception ex){Console.WriteLine(ex);Close();}
    }
}
}
