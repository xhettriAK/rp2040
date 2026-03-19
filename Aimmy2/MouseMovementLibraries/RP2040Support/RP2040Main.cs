using System.Windows;

namespace Discord2.MouseMovementLibraries.RP2040Support
{
    internal class RP2040Main
    {
        public bool Load()
        {
            if (RP2040Mouse.Open())
            {
                return true;
            }

            MessageBox.Show(
                "Unable to connect to the RP2040 host device.\n\n" +
                "Please verify:\n" +
                "- RP2040 is connected and detected\n" +
                "- rp2040_host_dll.dll is next to Discord executable\n" +
                "- hidapi.dll is next to Discord executable",
                "Discord"
            );
            return false;
        }
    }
}
