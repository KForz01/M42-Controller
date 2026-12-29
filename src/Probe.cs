using System;
using System.Collections.Generic;
using System.Threading;

namespace M42Tool
{
    /// <summary>
    /// V2.1.1 通信核心的只读/安全操作探针：m42probe.exe list|read|led ...
    /// 界面版与诊断版共用 DeviceSession，避免出现“UI 一套协议、脚本一套协议”。
    /// </summary>
    public static class Probe
    {
        public static int Main(string[] args)
        {
            string cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "read";
            try
            {
                if (cmd == "list") return ListOnly();
                if (cmd == "read") return ReadOnly();
                if (cmd == "led") return Led(args);
                if (cmd == "cpi-refresh") return CpiRefresh();
                if (cmd == "param-refresh") return ParamRefresh();
                if (cmd == "cpi-raw") return CpiRaw(args);
                if (cmd == "macro-click") return MacroClick(args);
                Console.WriteLine("用法：m42probe list | read | led <0-9> [brightness] | param-refresh | macro-click <keySlot> <macroId> [button] [holdMs]");
                return 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERROR: " + ex.Message);
                return 2;
            }
        }

        private static int ListOnly()
        {
            List<HidInfo> all = HidDevice.Enumerate(DeviceSession.Vid, DeviceSession.Pid);
            Console.WriteLine("VID_{0:X4}&PID_{1:X4} interfaces: {2}", DeviceSession.Vid, DeviceSession.Pid, all.Count);
            foreach (HidInfo i in all)
                Console.WriteLine("  " + i.Summary + "\r\n    " + i.Path);
            return 0;
        }

        private static DeviceSession Open()
        {
            DeviceSession s = new DeviceSession();
            s.Log += delegate(string line) { Console.WriteLine("[hid] " + line); };
            s.Connect();
            return s;
        }

        private static int ReadOnly()
        {
            using (DeviceSession s = Open())
            {
                M42Snapshot x = s.ReadAll();
                Console.WriteLine();
                Console.WriteLine("== CPI/profile ==");
                if (!x.HasConfig) Console.WriteLine("未收到 A0 块 1");
                else
                {
                    Console.WriteLine("active=" + (x.ActiveSlot + 1) + " mask=0x" + x.SlotMask.ToString("X2"));
                    for (int i = 0; i < CpiProto.SlotCount; i++)
                        Console.WriteLine("  {0}: {1} CPI", i + 1, x.Cpi[i]);
                    Console.WriteLine("block=" + HidDevice.ToHex(x.ConfigBlock));
                }

                Console.WriteLine();
                Console.WriteLine("== LED ==");
                if (!x.HasLed) Console.WriteLine("未收到 A4 状态");
                else
                {
                    Console.WriteLine("effect={0} speed={1} brightness={2}", x.LedEffect, x.LedSpeed, x.LedBrightness);
                    if (x.LedPalette != null) Console.WriteLine("palette=" + HidDevice.ToHex(x.LedPalette));
                }

                Console.WriteLine();
                Console.WriteLine("== key page ==");
                if (!x.HasKeys) Console.WriteLine("未收到 A0 块 2");
                else
                {
                    for (int i = 0; i < KeyMacroProto.SlotsPerFrame; i++)
                    {
                        Console.WriteLine("  [{0,2}] {1,-8} {2}",
                            i, KeyMacroProto.SlotNames[i],
                            KeyMacroProto.DescribeRecord(x.KeyPayload, i * 5));
                    }
                }

                Console.WriteLine();
                Console.WriteLine("== raw A0 reports ==");
                foreach (string h in x.RawReports) Console.WriteLine(h);
                return 0;
            }
        }

        private static int CpiRefresh()
        {
            using (DeviceSession s = Open())
            {
                M42Snapshot before = s.ReadAll();
                if (!before.HasConfig) throw new InvalidOperationException("读不到 CPI 配置，拒绝盲写。");
                Console.WriteLine("原样回写当前 profile：active={0}, mask=0x{1:X2}", before.ActiveSlot + 1, before.SlotMask);
                M42Snapshot after = s.ApplyCpi(before.Cpi, before.ActiveSlot, before.SlotMask, before.ConfigBlock,
                    before.ConfigData57, before.LedEffect, before.LedSpeed, before.LedBrightness, before.LedPalette);
                bool same = after.HasConfig && after.ActiveSlot == before.ActiveSlot && after.SlotMask == before.SlotMask;
                for (int i = 0; i < 8 && same; i++) same &= after.Cpi[i] == before.Cpi[i];
                Console.WriteLine(same ? "PASS：写入后回读一致。" : "WARN：写入后回读不一致。");
                if (!same && after.HasConfig)
                {
                    Console.WriteLine("after active={0} mask=0x{1:X2} block={2}",
                        after.ActiveSlot + 1, after.SlotMask, HidDevice.ToHex(after.ConfigBlock));
                    for (int i = 0; i < 8; i++)
                        Console.WriteLine("  {0}: before={1} after={2}", i + 1, before.Cpi[i], after.Cpi[i]);
                }
                return same ? 0 : 3;
            }
        }

        private static int ParamRefresh()
        {
            using (DeviceSession s = Open())
            {
                M42Snapshot before = s.ReadAll();
                if (!before.HasConfig || before.ConfigBlock == null || before.ConfigBlock.Length != 30)
                    throw new InvalidOperationException("读不到 30 字节 profile，拒绝写入参数。");

                byte[] b = before.ConfigBlock;
                int rate = CpiProto.GetReportCode(b);
                int lod = CpiProto.GetLodCode(b);
                int debounce = CpiProto.GetDebounceLevel(b);
                int cpi = before.Cpi[before.ActiveSlot];
                Console.WriteLine("原样回写传感器尾字节：{0:X2} {1:X2} {2:X2}（rate={3}, lod={4}, debounce={5}）",
                    b[27], b[28], b[29], rate, lod, debounce);

                M42Snapshot after = s.ApplyMouseParameters(b, before.ActiveSlot, cpi, rate, lod, debounce,
                    before.ConfigData57, before.LedEffect, before.LedSpeed, before.LedBrightness, before.LedPalette);
                bool same = after.HasConfig &&
                    after.ConfigBlock != null &&
                    after.ConfigBlock[27] == b[27] &&
                    after.ConfigBlock[28] == b[28] &&
                    after.ConfigBlock[29] == b[29];
                Console.WriteLine(same
                    ? "PASS：传感器参数写入后回读一致。"
                    : "WARN：传感器参数回读不一致，after=" + (after.HasConfig ? HidDevice.ToHex(after.ConfigBlock) : "none"));
                return same ? 0 : 4;
            }
        }

        private static int CpiRaw(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("用法：cpi-raw <30 字节 profile HEX>");
                return 1;
            }
            byte[] block = HidDevice.FromHex(args[1]);
            if (block.Length != 30)
            {
                Console.WriteLine("profile 必须是 30 字节，当前 " + block.Length);
                return 1;
            }
            int active = block[1];
            int raw = CpiProto.RawFromFrame(block[3 + active * 3], block[4 + active * 3]);
            using (DeviceSession s = Open())
            {
                s.CommitProfileBlock(block, active, CpiProto.CpiFromRaw(raw));
                M42Snapshot x = s.ReadAll();
                Console.WriteLine(x.HasConfig ? "block=" + HidDevice.ToHex(x.ConfigBlock) : "no readback");
            }
            return 0;
        }

        private static int Led(string[] args)
        {
            int effect = args.Length > 1 ? int.Parse(args[1]) : 0;
            int brightness = args.Length > 2 ? int.Parse(args[2]) : -1;
            using (DeviceSession s = Open())
            {
                s.ApplyLed(effect, -1, brightness, CpiProto.LedColorDefault);
                Thread.Sleep(200);
                M42Snapshot x = s.ReadAll();
                Console.WriteLine(x.HasLed
                    ? "readback effect=" + x.LedEffect + " speed=" + x.LedSpeed + " brightness=" + x.LedBrightness
                    : "no readback");
            }
            return 0;
        }

        private static int MacroClick(string[] args)
        {
            if (args.Length < 3)
            {
                Console.WriteLine("用法：macro-click <keySlot 0-10> <macroId 0-255> [button 1-3] [holdMs]");
                return 1;
            }
            int slot = int.Parse(args[1]);
            int id = int.Parse(args[2]);
            int button = args.Length > 3 ? int.Parse(args[3]) : 1;
            int hold = args.Length > 4 ? int.Parse(args[4]) : 50;

            using (DeviceSession s = Open())
            {
                M42Snapshot before = s.ReadAll();
                if (!before.HasKeys) throw new InvalidOperationException("读不到键位页，中止。");
                byte[] hd = KeyMacroProto.EncodeSimpleClickMacro(button, hold);
                if (!s.UploadMacro(id, hd)) throw new InvalidOperationException("宏体未确认。");
                byte[] rec = KeyMacroProto.MacroKeyRecord(id);
                s.WriteKeySlot(before.KeyPayload, slot, rec);
                Console.WriteLine("槽 " + slot + " 已绑定宏 #" + id + "（鼠标键 " + button + "，按住 " + hold + "ms）。");
            }
            return 0;
        }
    }
}
