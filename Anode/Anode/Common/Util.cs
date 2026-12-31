using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Anode.Common
{
    internal class Util
    {
        // Clone code taken from https://stackoverflow.com/questions/78536/deep-cloning-objects/78612#78612
        /// <summary>
        /// Creates a deep copy of a value provided
        /// </summary>
        // Uhh this uses a concerningly high amount of memory
        // This function is now kinda redundant due to changes in the rendering engine
        /*public static T Clone<T>(T source)
        {
            if (!typeof(T).IsSerializable)
            {
                throw new ArgumentException("The type must be serializable.", "source");
            }

            // Don't serialize a null object, simply return the default for that object
            if (Object.ReferenceEquals(source, null))
            {
                return default(T);
            }

            IFormatter formatter = new BinaryFormatter();
            Stream stream = new MemoryStream();
            using (stream)
            {
                formatter.Serialize(stream, source);
                stream.Seek(0, SeekOrigin.Begin);
                T output = (T)formatter.Deserialize(stream);
                stream.Dispose();
                return output;
            }
        }*/

        // Focus check, stack overflow link mentioned above
        // ^ I don't see a link above, I think this comment is copied from pre-split code????
        /// <summary>Returns true if the current application has focus, false otherwise</summary>
        public static bool ApplicationIsActivated()
        {
            // Find the window currently in front
            var activatedHandle = GetForegroundWindow();
            if (activatedHandle == IntPtr.Zero)
            {
                return false; // No window is currently activated
            }

            // Find the process ID of the frontend and currently active window
            var procId = Process.GetCurrentProcess().Id;
            int activeProcId;
            GetWindowThreadProcessId(activatedHandle, out activeProcId);

            // Check whether the process IDs match
            return activeProcId == procId;
        }


        [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int GetWindowThreadProcessId(IntPtr handle, out int processId);

        // Currently unused, but waiting until PartialNES is no longer supported.
        public static void ValidateOptions()
        {
            if (Properties.Settings.Default.NESCore > 1)
            {
                Properties.Settings.Default.NESCore = 0;
            }
        }

        // JIC there's a frontend change. The cores are built in a way that they should be able to swap frontend easily
        public static void ThrowError(string title, string msg)
        {
            MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // For older code, will be deprecated
        public static void ThrowErrorLegacy(string msg, string title)
        {
            ThrowError(title, msg);
        }

        // JIC there's a frontend change. The cores are built in a way that they should be able to swap frontend easily
        public static void ThrowWarn(string title, string msg)
        {
            MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // For older code, will be deprecated 
        public static void ThrowWarnLegacy(string msg, string title)
        {
            ThrowWarn(title, msg);
        }

        // JIC there's a frontend change. The cores are built in a way that they should be able to swap frontend easily
        // No legacy version for this one, this wasn't used in old code!
        public static void ThrowInfo(string title, string msg)
        {
            MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
