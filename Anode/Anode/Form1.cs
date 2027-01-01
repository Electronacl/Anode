// using NAudio.Wave;
using Anode.Base;
using Anode.Common;
using Anode.Cores.NES;
using Anode.Cores.NES.Nessie;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

/*
Copyright © 2026 Electronacl

Permission is hereby granted, free of charge, to any person obtaining a copy of this software 
and associated documentation files (the “Software”), to deal in the Software without restriction, 
including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, 
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, 
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial 
portions of the Software.

THE SOFTWARE IS PROVIDED “AS IS”, WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT 
LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. 
IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, 
WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE 
SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

namespace Anode
{
    public partial class AnodeMainUI : Form
    {
        // Anode windows
        Form aboutForm;
        Form optionForm;

        //Bitmap resized;

        // Initialise variables which are used later
        EmuCore emulator;
        string rompath;
        string romname;
        Thread processThread;
        // bool testenabled = false;
        PictureBox ScreenObject;

        // If the user cancels selecting a file, we don't want the program to hard reset
        bool fileUpdated = false;

        // Variables to do with pausing and frame advancing
        bool paused = false;
        bool waitingForFrame = false;

        // Throttling variables to ensure that the NES runs at a proper framerate rather than whatever the machine is
        // capable of
        bool throttled = true;
        double timetaken;
        Stopwatch throttler = new Stopwatch();

        // CRASH PREVENTION because WinForms sucks
        // basically, Windows tries to lock the bitmap that we're using and need to have unlocked for performance reasons, and that crashes the program
        bool canUpdate = true;
        bool strongCantUpdate = false;

        // Winforms stuff
        public AnodeMainUI()
        {
            // Winforms needs to do its thing
            InitializeComponent();

            // Add handlers for drag and dropping
            this.AllowDrop = true;
            this.DragEnter += new DragEventHandler(dragDropEnter);
            this.DragDrop += new DragEventHandler(dragDropFile);

            // Set the window caption based on the version name
            this.Text = $"Anode {Constants.version_name}";

            // Handle scaling events
            this.SizeChanged += ResizeComponents;

            // CRASH PREVENTION, again
            this.ResizeBegin += OnMoveStart;
            this.ResizeEnd += OnMoveEnd;

            // For locking
            ScreenObject = graphicsDisplayArea;

            // CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(Properties.Settings.Default.Locale);
            JustResize();
        }

        // Prevent the frame from updating if the window is resizing or being moved
        private void OnMoveStart(object sender, EventArgs e)
        {
            canUpdate = false;
        }

        // Then re-enable updates afterwards
        private void OnMoveEnd(object sender, EventArgs e)
        {
            canUpdate = true;
        }

        // Show to the user that they can, in fact, drag+drop via the cursor
        private void dragDropEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // It's a file - this can be dropped
                e.Effect = DragDropEffects.Copy;
            }
            else
            {
                // It's not a file and we can ignore it
                e.Effect = DragDropEffects.None;
            }
        }

        // A file has been dropped! Let's reset the emulator to handle this new file.
        private void dragDropFile(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Any())
            {
                // We now know that there's a file, if the user drops a ton let's just use the 1st one.
                rompath = files.First();
                // Bring the form into focus (as they're probably focused on explorer)
                this.Activate();
                // And now start the emulator
                init_Emulator();
            }
        }

        private void openToolStripMenuItem_Click(object sender, EventArgs e)
        {
            fileUpdated = false;
            // Base code from
            // https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.openfiledialog
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.InitialDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                openFileDialog.Filter = "NES Files|*.nes|All files (*.*)|*.*"; // .nes files are used
                openFileDialog.FilterIndex = 1;
                openFileDialog.RestoreDirectory = true;

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    //Get the path of specified file
                    rompath = openFileDialog.FileName;
                    fileUpdated = true;
                }
            }
            if (rompath != null && fileUpdated == true)
            {
                // A new ROM has been added, so the emulator should start
                // A new thread is created to run the emulator

                init_Emulator();
            }
        }

        void Run_Emulator()
        {
            // Determine which emulator to use
            switch (Path.GetExtension(rompath).ToLower())
            {
                case ".nes":
                    // It's a NES file! Choose which emulator to create based on the
                    // user's preference.
                    switch (Properties.Settings.Default.NESCore)
                    {
                        case 0:
                            emulator = new PartialNES();
                            break;
                        case 1:
                            emulator = new NessieCore();
                            break;
                    }
                    break;
            }

            // And then give the emulator the instruction to initialise fully and start.
            emulator.HardReset(rompath);

            // If a DB is supported or the cartridge contains the name, this can be handled by the core
            string romHeader = emulator.GetTitle();
            // Otherwise, we just use the file name
            if (romHeader == "") { romHeader = romname; }

            // Set the window caption to show the cartridge name, emulator name and version: e.g. AccuracyCoin.nes - Anode 2.0.0
            this.ChangeTitle($"{romname} - Anode {Constants.version_name}");
            
            // Start the throttler
            throttler.Start();

            // This loop occurs forever until a crash. Ideally, we want to pause rather than crash for basically everything as a pause
            // can be recovered from. Crashing the CPU is only really helpful in debugging.
            while (emulator.CanEmulatorRun())
            {
                // Check if the emulator is actually supposed to be doing its task
                if (!paused || waitingForFrame)
                {
                    // Tell the emulator to run until it has completed a frame
                    emulator.AdvanceFrame();

                    // Spin until it can actually display the frame
                    // Don't pause throttler as that causes the emulator to respond slowly on a fast PC, which would be ironic to the user tbh.
                    SpinWait.SpinUntil(() => canUpdate);

                    // Actually render
                    RenderSizedBitmap(emulator.GetRenderer().internalBitmap);

                    // Handle throttling if enabled
                    if (throttled && !waitingForFrame)
                    {
                        // Find how fast the device is supposed to run at.
                        float timerequired = emulator.GetSpeed();

                        // Wait!!! This basically just forces fast PCs to run at a normal speed.
                        timetaken = ((double)throttler.ElapsedTicks + 5d) / (double)Stopwatch.Frequency;
                        while (timetaken < timerequired)
                        {
                            // Spin loop
                            timetaken = ((double)throttler.ElapsedTicks) / (double)Stopwatch.Frequency;
                        }

                        // Reset the throttler
                        throttler.Reset();
                        throttler.Start();
                    }

                    // Setup the next frame
                    waitingForFrame = false;
                }
            }

            // Idk what happens if you leave a timer going indefinitely, but I don't feel like finding out
            throttler.Stop();

            // debug, ignore
            Console.WriteLine("Stopped running emulation");

            // Disable the menu items that only work when running
            enableMenuItem(pauseToolStripMenuItem, false);
            enableMenuItem(advanceFrameToolStripMenuItem, false);
        }

        private void hardResetToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Effectively power cycles and resets all RAM and registers.
            init_Emulator();
        }

        /*private void debugTestToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Unused code from an earlier version with the debug tests accessible
            // Still here as I might allow the user to use the tests
            testenabled = !testenabled;
            Console.WriteLine($"Testing: {testenabled}");
        }*/

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Allow Winforms to quit normally
            base.OnFormClosing(e);

            // Properly close and prevent it from running in the background
            if (processThread != null)
            {
                processThread.Abort();
            }
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case 0x0112:
                    // Command, could be maximise/restore
                    int command = m.WParam.ToInt32() & 0xFFF0; // Get lower 4 nybbles and exclude the last one
                    if (command == 0xF030 || command == 0xF120)
                    {
                        // Maximise or restore anims
                        // Pause!
                        Console.WriteLine("MAX/REST");
                        //canUpdate = false;
                        strongCantUpdate = true;
                    }
                    /*
                    if (command == 0xF030 || command == 0xF120)
                    {
                        // Maximise or restore anims
                        // Pause!
                        Console.WriteLine("MAX/REST");
                        canUpdate = false;
                    }*/
                    break;
                case 0x0232:
                    strongCantUpdate = false;
                    break;
                case 0x0005:
                    // On finish resize
                    // Unpause!
                    //Console.WriteLine("FINMAX");
                    //canUpdate = true;
                    //canUpdate = true;
                    strongCantUpdate = false;
                    break;
            }

            // And then allow WNdProc to execute as normal
            base.WndProc(ref m);
        }

        private void init_Emulator()
        {
            // Basically resets the entire emulator. Equivalent to power on/hard reset
            romname = Path.GetFileName(rompath);

            // Display temp name until the core has loaded
            this.Text = $"{romname} (Anode {Constants.version_name})";

            // Reset toolstrip buttons to their standard state - unpaused, reset enabled
            // Also maybe this should be changed so that the user can leave the pause on when resetting?
            // There's not much point in doing that though other than frame advancing for boot debug...
            pauseToolStripMenuItem.Text = "Pause";
            pauseToolStripMenuItem.Enabled = true;
            hardResetToolStripMenuItem.Enabled = true;

            // Is the thread still running? Well if it is, it won't be for much longer
            if (processThread != null)
            {
                processThread.Abort();
            }

            // Create a new thread for the emulator and start running it as a background task
            // This is because if we run it here, then it's on the same thread as the UI, which basically just locks up the window and
            // gives the absolute classic "x is not responding" message that we're probably all too familiar with by now.
            processThread = new Thread(Run_Emulator);
            processThread.SetApartmentState(ApartmentState.STA);
            processThread.IsBackground = true;
            processThread.Start();
        }

        private void enableMenuItem(ToolStripMenuItem menuItem, bool enabled)
        {
            // It does what it says
            // This is literally just a way of getting around thread problems
            this.BeginInvoke(new MethodInvoker(delegate ()
            {
                menuItem.Enabled = enabled;
            }));
        }

        private void ChangeTitle(string newname)
        {
            // This also does what it says
            // This is literally just a way of getting around thread problems
            this.BeginInvoke(new MethodInvoker(delegate ()
            {
                this.Text = newname;
            }));
        }

        private void pauseToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Toggle whether the emulator is paused or not.
            paused = !paused;
            if (paused)
            {
                pauseToolStripMenuItem.Text = "Play";
                enableMenuItem(advanceFrameToolStripMenuItem, true);
            }
            else
            {
                pauseToolStripMenuItem.Text = "Pause";
                enableMenuItem(advanceFrameToolStripMenuItem, false);
            }
        }

        private void advanceFrameToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Tell the emulator thread to advance 1 frame
            waitingForFrame = true;
        }

        private void aboutToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Create a new about window and open it
            aboutForm = new AnodeAbout();
            aboutForm.Show();
        }

        private void disableThrottlerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Toggle the throttler
            throttled = !throttled;
            throttlerToolStripMenuItem.Text = "Throttler " + (throttled ? "enabled" : "disabled");
            throttlerToolStripMenuItem.Checked = throttled;
        }

        private void optionsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Create a new options window and open it
            optionForm = new AnodeOptions();
            optionForm.Show();
        }

        /// <summary>
        /// This creates a new bitmap to fit the screen size and displays it
        /// </summary>
        /// <param name="originMap">The unscaled bitmap</param>
        private void RenderSizedBitmap(Bitmap originMap)
        {
            // If there's already a bitmap, delete it to prevent a memory leak
            /*if (resized != null)
            {
                resized.Dispose();
            }*/

            // Find the amount to scale the image by based on the window size
            // Actual size is 10px smaller than width and I have zero idea why, FIX WINFORMS MOJANG
            double scaleModifier;
            int usedHeight = this.Height - 62;
            int usedWidth = this.Width - 15;
            if ((double)usedWidth / (double)originMap.Width  > (double)usedHeight / (double)originMap.Height)
            {
                scaleModifier = (double)usedHeight / (double)originMap.Height;
            }
            else
            {
                scaleModifier = (double)usedWidth / (double)originMap.Width;
            }

            try
            {
                // Create a new image with this new scale
                using (Bitmap resized = ResizeImage(originMap, (int)(originMap.Width * scaleModifier), (int)(originMap.Height * scaleModifier)))
                {
                    // Now do the rendering!
                    lock (ScreenObject)
                    {
                        // Update the frame
                        if (graphicsDisplayArea.InvokeRequired)
                        {
                            graphicsDisplayArea.Invoke(new MethodInvoker(
                                delegate ()
                                {
                                    // This method runs if something is using the object
                                    graphicsDisplayArea.Width = this.Width - 15;
                                    graphicsDisplayArea.Height = this.Height - 62;
                                    graphicsDisplayArea.Image = resized;
                                    graphicsDisplayArea.Update();
                                }));
                        }
                        else
                        {
                            // Otherwise, just update
                            graphicsDisplayArea.Width = this.Width - 15;
                            graphicsDisplayArea.Height = this.Height - 62;
                            graphicsDisplayArea.Image = resized;
                            graphicsDisplayArea.Update();
                        }
                    }
                }
            }
            catch
            {
                lock (ScreenObject)
                {
                    // Update the frame
                    if (graphicsDisplayArea.InvokeRequired)
                    {
                        graphicsDisplayArea.Invoke(new MethodInvoker(
                            delegate ()
                            {
                                // This method runs if something is using the object
                                graphicsDisplayArea.Width = this.Width - 15;
                                graphicsDisplayArea.Height = this.Height - 62;
                                graphicsDisplayArea.Update();
                            }));
                    }
                    else
                    {
                        // Otherwise, just update
                        graphicsDisplayArea.Width = this.Width - 15;
                        graphicsDisplayArea.Height = this.Height - 62;
                        graphicsDisplayArea.Update();
                    }
                }
            }
            

            
        }

        private void ResizeComponents(object sender, EventArgs e)
        {
            // This is so stupid
            JustResize();
        }

        private void JustResize()
        {
            // Because no
            // ^ ELABORATE, PAST ME!!!!

            if (strongCantUpdate)
            {
                return;
            }

            if (emulator != null)
            {
                // AAAAAAAA
                RenderSizedBitmap(emulator.GetRenderer().internalBitmap);
                return;
            }


            // Anyways all this does is update the picturebox to use the window size.
            if (graphicsDisplayArea.InvokeRequired)
            {
                graphicsDisplayArea.Invoke(new MethodInvoker(
                    delegate ()
                    {
                        // This method runs if something is using the object
                        graphicsDisplayArea.Width = this.Width - 15;
                        graphicsDisplayArea.Height = this.Height - 62;
                        graphicsDisplayArea.Update();
                    }));
            }
            else
            {
                // Otherwise, just update
                graphicsDisplayArea.Width = this.Width - 15;
                graphicsDisplayArea.Height = this.Height - 62;
                graphicsDisplayArea.Update();
            }
        }

        /// <summary>
        /// Resize the image to the specified width and height.
        /// </summary>
        /// <param name="image">The image to resize.</param>
        /// <param name="width">The width to resize to.</param>
        /// <param name="height">The height to resize to.</param>
        /// <returns>The resized image.</returns>
        public static Bitmap ResizeImage(Image image, int width, int height)
        {
            // Create a new image and rectangle to draw to
            var destRect = new Rectangle(0, 0, width, height);
            var destImage = new Bitmap(width, height);

            // Set resolution of the new image
            destImage.SetResolution(image.HorizontalResolution, image.VerticalResolution);

            // Now scale
            using (var graphics = Graphics.FromImage(destImage))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor; // This gives the pixel-y look, I should allow the user to choose
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                using (var wrapMode = new ImageAttributes())
                {
                    wrapMode.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.DrawImage(image, destRect, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, wrapMode);
                }
            }

            return destImage;
        }
    }
}
