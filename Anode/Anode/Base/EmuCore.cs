using Anode.Common;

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

namespace Anode.Base
{
    internal interface EmuCore
    {
        // This should return the object that handles draw code.
        Renderer GetRenderer();

        // This should return a buffer of audio in standard waveform format. Currently, only 8-bit 44.1kHz is supported.
        byte[] GetAudioBuffer();

        // This should return the name of the game if present in ROM data or a database, if not it should return a
        // blank string for the frontend to handle it instead
        string GetTitle();

        // This should return an array of bytes used as flags for the frontend to understand what the core can do.
        // Byte 0:
        // - Supports soft reset
        // - Has audio
        // - Has video
        byte[] GetCompatibleFeatures();

        // This should process all data for next frame and finish with the final output ready
        void AdvanceFrame();

        // This should reset as if from a power on after being unplugged for a while - cleared RAM and all registers reset
        void HardReset(string ROM);

        // This should reset as if the "Reset" button is pressed on the console. RAM may not clear and some registers may retain info
        void SoftReset();

        // This should return whether the core can still run, so should be false if the core has crashed.
        bool CanEmulatorRun();

        // This should return the time each frame takes.
        // For cores emulating VRR (e.g. Vectrex or other vector display), this can change when processing the next frame
        float GetSpeed();
    }
}
