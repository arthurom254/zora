
using System.Diagnostics;
using UnityEngine;

namespace Slingtone
{
    public class RestartApplication : MonoBehaviour
    {
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4))
            {
                Restart();
            }
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5))
            {
                Application.Quit();
            }
        }

        public void Restart()
    {
        string exe = Application.dataPath.Replace("_Data", ".exe");

        System.IO.File.WriteAllText("gaza.bat",
            $@"@echo off
            echo '[RESTART] [5] Please Wait....'
            timeout /t 1 /nobreak > nul
            echo '[RESTART] [4] Please Wait....'
            timeout /t 1 /nobreak > nul
            echo '[RESTART] [3] Please Wait....'
            timeout /t 1 /nobreak > nul
            echo '[RESTART] [2] Please Wait....'
            timeout /t 1 /nobreak > nul
            echo '[RESTART] [1] Please Wait....'
            timeout /t 1 /nobreak > nul
            start """" ""{exe}""
            ");

                Process.Start("gaza.bat");
                Application.Quit();
            }
    }
}
