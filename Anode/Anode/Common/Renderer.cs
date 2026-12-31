using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Media.Media3D;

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

namespace Anode.Common
{
    // Thanks to https://stackoverflow.com/questions/7768711/setpixel-is-too-slow-is-there-a-faster-way-to-draw-to-bitmap
    // for the code to speed up bitmap drawing
    internal class Renderer
    {
        // Init variables
        public Bitmap internalBitmap; // Stores the bitmap used for internal rendering
        BitmapData outputData; // Pixel lock data
        int stride; // Something to do with pixel lock
        bool finishedFrame = true; // Juuust in case

        public Renderer (int width, int height)
        {
            // Create a new bitmap with the intended size
            internalBitmap = new Bitmap(width, height);
        }

        public void InitFrame()
        {
            // Redundancy: finish the last frame if that hasn't happened already
            // This prevents the bits from being locked twice and crashing
            if (!finishedFrame)
            {
                FinishFrame();
            }
            finishedFrame = false;

            // Lock the entire bitmap so we can write to it directly
            outputData = internalBitmap.LockBits(new Rectangle(0, 0, internalBitmap.Width, internalBitmap.Height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            stride = outputData.Stride;
        }

        public void FinishFrame()
        {
            // Unlock all bits in the bitmap
            internalBitmap.UnlockBits(outputData);
            finishedFrame = true;
        }

        public void SetPixel(int x, int y, byte r, byte g, byte b)
        {
            // Directly modifies memory addresses that store pixel values for faster drawing
            // because Bitmap.SetPixel() is one of the slowest thinmgs I have ever witnessed
            unsafe
            {
                byte* ptr = (byte*)outputData.Scan0;
                ptr[(x * 3) + y * stride] = b;
                ptr[(x * 3) + y * stride + 1] = g;
                ptr[(x * 3) + y * stride + 2] = r;
            }
        }
    }
}
