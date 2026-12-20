using System;
using System.IO;
// Stand-in only inside the isolated menu routing test.
class Target {
  static void Main(string[] args) {
    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"routes.txt"),
                       (args.Length==0?"/home":args[0])+"\n");
  }
}
