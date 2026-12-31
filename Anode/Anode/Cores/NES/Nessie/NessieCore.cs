using Anode.Base;
using Anode.Common;
using System;
using System.IO;

namespace Anode.Cores.NES.Nessie
{
    internal class NessieCore : EmuCore
    {
        // Unused, intended for future use
        // ALSO THAT'S A LOTTA MODIFIERS
        static public readonly ulong NessieVersion = 4;

        // Clock timing variables, these increment & reset
        byte PPUClock;
        byte CPUClock;
        //byte APUClock;

        // The point where CPU/PPU resets
        byte MaxPPU;
        byte MaxCPU;

        // Each split part of the core is saved here
        _2a03 CPU;
        _2c0x PPU;
        NESIO IO;

        // Rendering engine
        Renderer renderer;

        // Dev features that are only used for testing
        // Sometimes I forget to exclude them in the release and then rush a hotfix
        bool devmode = false;
        Tester tester;
        
        // OAM DMA transfer values
        bool OAM_Cycle;
        byte OAM_Temp_Value;

        void EmuCore.AdvanceFrame()
        {
            // Tell the renderer that we've finished rendering and a new frame must be started
            renderer.InitFrame();
            
            // Whilst a frame is in the process of running AND the CPU hasn't crashed
            while (!PPU.FrameComplete && !CPU.halt)
            {
                // Run a CPU cycle!
                if (CPUClock == MaxCPU)
                {
                    // Run an APU cycle! (They're the same chip)
                    CPU.APU.RunAPUFrame();

                    if (!IO.OAMDMA)
                    {
                        // Standard cycle

                        // Set the address bus as it should start this cycle on
                        CPU.AddressBus = CPU.DelayedAddr;

                        // Check whether an NMI should occur
                        CPU.NMIConditionsMet = PPU.CheckNMIConditions();

                        if (CPU.getRequired)
                        {
                            // The next cycle is a "Get" cycle
                            // Data bus is set beforehand for this instruction to use
                            if (CPU.AddressBus >= 0x2000 && CPU.AddressBus < 0x4000)
                            {
                                // PPU read
                                CPU.DataBus = PPU.CPU_Read_PPU(CPU.AddressBus);
                            }
                            else if (CPU.AddressBus == 0x4015)
                            {
                                // CPU internal read
                                // Do absolutely nothing!
                            }
                            else
                            {
                                // Cartridge, IO, or internal RAM read
                                CPU.DataBus = IO.ReadCPU(CPU.AddressBus, CPU.DataBus);
                            }

                            // CPU can now perform its action
                            CPU.RunCycle();
                        }
                        else
                        {
                            // The next cycle is a "Put" cycle
                            // CPU performs action first to put a value onto the data bus
                            CPU.RunCycle();

                            // Set the data bus value to DL
                            CPU.DataBus = CPU.DataLatch;

                            if (CPU.AddressBus >= 0x2000 && CPU.AddressBus < 0x4000)
                            {
                                // Write to PPU
                                PPU.CPU_Write_PPU(CPU.AddressBus, CPU.DataBus);
                            }
                            else
                            {
                                // Write to IO, cartridge, or RAM
                                IO.WriteCPU(CPU.AddressBus, CPU.DataBus);
                            }
                        }
                    }
                    else
                    {
                        // This is here as I'm also adding DMC DMA somewhen
                        // CPU would also need to run but would only do APU.
                        if (IO.OAMDMA)
                        {
                            if (IO.OAMDMAInit < (CPU.CPU_Cycle ? 2 : 1))
                            {
                                // Blank cycles - I just use these to init.
                                OAM_Cycle = false;
                                IO.OAMDMAInit++;
                                OAM_Temp_Value = CPU.DataBus;
                            }
                            else
                            {
                                if (!OAM_Cycle)
                                {
                                    // Read cycle gets value
                                    OAM_Temp_Value = IO.ReadCPU((ushort)((IO.OAM_POS << 8) | IO.OAMDMAAddr), OAM_Temp_Value);
                                }
                                else
                                {
                                    // Write cycle puts value into OAM
                                    PPU.OAM[IO.OAMDMAAddr] = OAM_Temp_Value;
                                    IO.OAMDMAAddr++;
                                    if (IO.OAMDMAAddr == 0x00)
                                    {
                                        IO.OAMDMA = false;
                                    }
                                }
                                OAM_Cycle = !OAM_Cycle;
                            }
                            // RDY is enabled iirc
                            // RDY_history |= 1;
                        }
                    }
                }

                // Run a PPU cycle!
                if (PPUClock == MaxPPU)
                {
                    PPU.Run_PPU();

                    // Set a pixel if the PPU requests it
                    if (PPU.RenderPixel)
                    {
                        renderer.SetPixel(PPU.xRender - 1, PPU.yRender, PPU.r, PPU.g, PPU.b);
                    }
                }

                // Decrement clocks
                PPUClock--;
                CPUClock--;
                //APUClock--;

                if (PPUClock == 0)
                {
                    PPUClock = MaxPPU;
                }
                if (CPUClock == 0)
                {
                    CPUClock = MaxCPU;
                }
                //APUClock = CPUClock;
            }

            if (CPU.halt)
            {
                // Testing stuff for RAM based tests
                if (devmode)
                {
                    tester.Test_Ram(IO.RAM);
                    CPU.tracelog.Close();
                }
            }

            // Finish up and render!
            PPU.FrameComplete = false;
            CPU.APU.apuFrameIndex = 0;
            renderer.FinishFrame();
        }

        bool EmuCore.CanEmulatorRun()
        {
            // Tell the frontend whether the core is capable of doing anything else
            return !CPU.halt && IO.compatible;
        }

        byte[] EmuCore.GetAudioBuffer()
        {
            // Unused atm!
            throw new NotImplementedException();
        }

        byte[] EmuCore.GetCompatibleFeatures()
        {
            // Byte 0:
            // x
            // x
            // Supports video
            byte[] features =
            {
                0b00000100
            };
            return features;
        }

        Renderer EmuCore.GetRenderer()
        {
            // Just reterns the graphics stuff
            return renderer;
        }

        float EmuCore.GetSpeed()
        {
            // Currently only compatible with NTSC, not quite able to do PAL just yet
            return 1 / 60f;
        }

        string EmuCore.GetTitle()
        {
            // Incapable of getting titles atm, feature will be implemented somewhen
            return "";
        }

        void EmuCore.HardReset(string ROM)
        {
            // Reset all core cores
            // yes that is what they are called now, core cores
            CPU = new _2a03();
            PPU = new _2c0x();
            IO = new NESIO();

            // Load the ROM to be parsed, as well as region and compatibility checked
            IO.LoadCart(ROM);

            // Set the cycle ratio per master clock based on the region
            MaxPPU = (byte)(IO.region ? 4 : 5);
            MaxCPU = (byte)(IO.region ? 12 : 16);

            // Make it so that clocks will reset instantly
            PPUClock = MaxPPU;
            CPUClock = MaxCPU;

            // Set the PC's initial location
            CPU.PC = (ushort)((IO.ReadCPU(0xFFFD, 0) << 8) | IO.ReadCPU(0xFFFC, 0));

            // For running nestest headless
            /*if (devmode)
            {
                // CPU.PC = 0xC000;
            }*/

            // Set the CPU to be on get mode immediately, and set its address bus to the PC
            CPU.getRequired = true;
            CPU.DelayedAddr = CPU.PC;

            // Initialise the rendering area based on the resolution of the NES
            renderer = new Renderer(32 * 8, (30 * 8) - (IO.region ? 0 : 1));

            // Enables tracelog and testing for debugging
            // DON'T DO THIS, it's a big hit to performance (especially if you're not on an SSD) and can take up a lot of disc space
            if (devmode)
            {
                tester = new Tester();
                CPU.tracepath = System.IO.Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath) + "\\tracelog.txt";
                CPU.tracelog = new StreamWriter(CPU.tracepath);
                CPU.logging = devmode;
            }

            // Set the PPU's graphics data info
            PPU.CHRData = IO.CHRData;
            PPU.MirrorMode = (IO.Header[6] & 1) == 0;
            PPU.IsCHRData = IO.Header[5] == 0;
        }

        void EmuCore.SoftReset()
        {
            // Again, this will be implemented later but there's bigger problems atm!
            throw new NotImplementedException();
        }
    }
}
