using System;
using System.Runtime.InteropServices;

namespace ResSwitchApp
{
    // 通过 NVAPI 让显卡真正“创建”自定义分辨率（等同 NVIDIA 控制面板里的那一套调用）
    static class NvDisp
    {
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr Query(uint id);

        [StructLayout(LayoutKind.Sequential)]
        struct NV_TIMINGEXT
        {
            public uint flag;
            public ushort rr;
            public uint rrx1k;
            public uint aspect;
            public ushort rep;
            public uint status;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 40)] public byte[] name;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NV_TIMING
        {
            public ushort HVisible, HBorder, HFrontPorch, HSyncWidth, HTotal;
            public byte HSyncPol;
            public ushort VVisible, VBorder, VFrontPorch, VSyncWidth, VTotal;
            public byte VSyncPol;
            public ushort interlaced;
            public uint pclk;
            public NV_TIMINGEXT etc;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NV_TIMING_INPUT
        {
            public uint version;
            public uint width;
            public uint height;
            public float rr;
            public uint flagBits;
            public uint type;
            public uint res0;
            public uint res1;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NV_CUSTOM_DISPLAY
        {
            public uint version;
            public uint width;
            public uint height;
            public uint depth;
            public uint colorFormat;
            public float px, py, pw, ph;
            public float xRatio, yRatio;
            public NV_TIMING timing;
            public uint hwModeSetOnly;
        }

        delegate int DelInit();
        delegate int DelIdByName(IntPtr name, out uint id);
        delegate int DelGetTiming(uint displayId, ref NV_TIMING_INPUT input, ref NV_TIMING timing);
        delegate int DelTry(uint[] ids, uint count, ref NV_CUSTOM_DISPLAY cd);
        delegate int DelSave(uint[] ids, uint count, uint a, uint b);
        delegate int DelRevert(uint[] ids, uint count);
        delegate int DelEnum(uint displayId, uint index, IntPtr customDisplay);
        delegate int DelDelete(IntPtr ids, uint count, IntPtr customDisplay);

        static DelGetTiming _getTiming;
        static DelTry _try;
        static DelSave _save;
        static DelRevert _revert;
        static DelEnum _enum;
        static DelDelete _del;
        static bool _inited;
        static uint _displayId;
        static string _err = "";

        public static string LastError { get { return _err; } }

        static T Fn<T>(uint id) where T : class
        {
            try
            {
                IntPtr p = Query(id);
                if (p == IntPtr.Zero) return null;
                return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
            }
            catch { return null; }
        }

        public static bool Ready()
        {
            if (_inited) return _displayId != 0;
            _inited = true;
            try
            {
                DelInit init = Fn<DelInit>(0x0150e828);
                if (init == null) { _err = "本机没有 NVAPI"; return false; }
                if (init() != 0) { _err = "NVAPI 初始化失败"; return false; }

                DelIdByName byName = Fn<DelIdByName>(0xae457190);
                _getTiming = Fn<DelGetTiming>(0x175167e9);
                _try = Fn<DelTry>(0x1f7db630);
                _save = Fn<DelSave>(0x49882876);
                _revert = Fn<DelRevert>(0xcbbd40f0);
                _enum = Fn<DelEnum>(0xa2072d59);
                _del = Fn<DelDelete>(0x552e5b9b);
                if (byName == null || _getTiming == null || _try == null || _save == null)
                {
                    _err = "NVAPI 接口不完整"; return false;
                }

                foreach (string n in new string[] { "\\\\.\\DISPLAY1", "\\\\DISPLAY1", "DISPLAY1" })
                {
                    IntPtr s = Marshal.StringToHGlobalAnsi(n);
                    uint id = 0;
                    int r = byName(s, out id);
                    Marshal.FreeHGlobal(s);
                    if (r == 0 && id != 0) { _displayId = id; return true; }
                }
                _err = "找不到 NVIDIA 显示输出";
                return false;
            }
            catch (Exception ex) { _err = ex.Message; return false; }
        }

        // 返回 0 = 创建成功（分辨率已写入驱动，之后可用 ChangeDisplaySettingsEx 切换）
        public static int Create(int w, int h, int hz)
        {
            _err = "";
            if (!Ready()) return -1;

            NV_TIMING tm = new NV_TIMING();
            tm.etc.name = new byte[40];
            bool got = false;
            int[] types = new int[] { 0, 6, 4 };
            int[] rates = new int[] { hz, 240, 165, 144, 120, 60 };
            foreach (int rate in rates)
            {
                foreach (int tp in types)
                {
                    NV_TIMING_INPUT ti = new NV_TIMING_INPUT();
                    ti.version = 32u | (1u << 16);
                    ti.width = (uint)w;
                    ti.height = (uint)h;
                    ti.rr = rate;
                    ti.flagBits = 0;
                    ti.type = (uint)tp;
                    tm = new NV_TIMING();
                    tm.etc.name = new byte[40];
                    if (_getTiming(_displayId, ref ti, ref tm) == 0) { got = true; break; }
                }
                if (got) break;
            }
            if (!got) { _err = "显卡算不出该尺寸的时序"; return -2; }

            NV_CUSTOM_DISPLAY cd = new NV_CUSTOM_DISPLAY();
            cd.version = (uint)(Marshal.SizeOf(typeof(NV_CUSTOM_DISPLAY)) | (1 << 16));
            cd.width = (uint)w;
            cd.height = (uint)h;
            cd.depth = 32;
            cd.px = 0; cd.py = 0; cd.pw = 1f; cd.ph = 1f;
            cd.xRatio = 1f; cd.yRatio = 1f;
            cd.timing = tm;
            cd.hwModeSetOnly = 0;

            uint[] ids = new uint[] { _displayId };
            int r1 = _try(ids, 1, ref cd);
            if (r1 != 0) { _err = "显卡拒绝该时序(代码 " + r1 + ")"; return r1; }

            int r2 = _save(ids, 1, 0, 0);
            if (r2 != 0)
            {
                if (_revert != null) _revert(ids, 1);
                _err = "写入驱动失败(代码 " + r2 + ")";
                return r2;
            }
            return 0;
        }

        // ────────── 自定义分辨率清单管理 ──────────

        static IntPtr NewCustomBuf(int size)
        {
            IntPtr buf = Marshal.AllocHGlobal(size);
            for (int k = 0; k < size; k++) Marshal.WriteByte(buf, k, 0);
            Marshal.WriteInt32(buf, 0, size | (1 << 16));   // version 必须写，否则 Enum 返回 -9
            return buf;
        }

        // 驱动里现存的全部自定义分辨率（按驱动里的顺序）
        public static System.Collections.Generic.List<int[]> ListCustom()
        {
            System.Collections.Generic.List<int[]> list = new System.Collections.Generic.List<int[]>();
            if (!Ready()) return list;
            int size = Marshal.SizeOf(typeof(NV_CUSTOM_DISPLAY));
            try
            {
                for (uint i = 0; i < 128; i++)
                {
                    IntPtr buf = NewCustomBuf(size);
                    int r = _enum(_displayId, i, buf);
                    if (r != 0) { Marshal.FreeHGlobal(buf); break; }
                    NV_CUSTOM_DISPLAY cd = (NV_CUSTOM_DISPLAY)Marshal.PtrToStructure(buf, typeof(NV_CUSTOM_DISPLAY));
                    Marshal.FreeHGlobal(buf);
                    list.Add(new int[] { (int)cd.width, (int)cd.height });
                }
            }
            catch (Exception ex) { _err = ex.Message; }
            return list;
        }

        // 撤掉“试应用”状态。驱动有时把某条自定义时序留在 trial 里，delete 会返回 -1，
        // 先 revert 再删就能成功（实测 1728×1600 就是这种情况）。
        public static int RevertTrial()
        {
            _err = "";
            if (!Ready()) return -1;
            if (_revert == null) return -1;
            try
            {
                uint[] ids = new uint[] { _displayId };
                return _revert(ids, 1);
            }
            catch (Exception ex) { _err = ex.Message; return -1; }
        }

        // 删掉一条指定尺寸的自定义分辨率（驱动里同名尺寸有多条时删最前面那条）
        public static int DeleteCustom(int w, int h)
        {
            _err = "";
            if (!Ready()) return -1;
            if (_enum == null || _del == null) { _err = "NVAPI 没有删除接口"; return -1; }
            int size = Marshal.SizeOf(typeof(NV_CUSTOM_DISPLAY));
            try
            {
                for (uint i = 0; i < 128; i++)
                {
                    IntPtr buf = NewCustomBuf(size);
                    int r = _enum(_displayId, i, buf);
                    if (r != 0) { Marshal.FreeHGlobal(buf); break; }
                    NV_CUSTOM_DISPLAY cd = (NV_CUSTOM_DISPLAY)Marshal.PtrToStructure(buf, typeof(NV_CUSTOM_DISPLAY));
                    if ((int)cd.width == w && (int)cd.height == h)
                    {
                        IntPtr ids = Marshal.AllocHGlobal(4);
                        Marshal.WriteInt32(ids, 0, (int)_displayId);
                        int rd = _del(ids, 1, buf);
                        Marshal.FreeHGlobal(ids);
                        Marshal.FreeHGlobal(buf);
                        if (rd != 0) _err = "删除失败(代码 " + rd + ")";
                        return rd;
                    }
                    Marshal.FreeHGlobal(buf);
                }
                _err = "驱动里没有这条自定义分辨率";
                return -2;
            }
            catch (Exception ex) { _err = ex.Message; return -3; }
        }
    }
}
