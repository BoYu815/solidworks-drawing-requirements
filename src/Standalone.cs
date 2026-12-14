using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace DrawingDraft {
    class Standalone {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread] static void Main(){
            SetProcessDPIAware(); Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Editor(()=>Reader.Connect(0)));
        }
    }
}
