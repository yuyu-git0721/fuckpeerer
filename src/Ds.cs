using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CamGuard
{
    internal static class DsGuid
    {
        public static readonly Guid CLSID_SystemDeviceEnum = new Guid("62BE5D10-60EB-11D0-BD3B-00A0C911CE86");
        public static readonly Guid CLSID_FilterGraph = new Guid("E436EBB3-524F-11CE-9F53-0020AF0BA770");
        public static readonly Guid CLSID_CaptureGraphBuilder2 = new Guid("BF87B6E1-8C27-11D0-B3F0-00AA003761C5");
        public static readonly Guid CLSID_SampleGrabber = new Guid("C1F400A0-3F08-11D3-9F0B-006008039E37");
        public static readonly Guid CLSID_NullRenderer = new Guid("C1F400A4-3F08-11D3-9F0B-006008039E37");

        public static readonly Guid IID_IBaseFilter = new Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770");
        public static readonly Guid IID_IPropertyBag = new Guid("55272A00-42CB-11CE-8135-00AA004BB851");

        public static readonly Guid CATEGORY_VideoInputDevice = new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
        public static readonly Guid PIN_CATEGORY_CAPTURE = new Guid("FB6C4281-0353-11D1-905F-0000C0CC16BA");
        public static readonly Guid PIN_CATEGORY_PREVIEW = new Guid("FB6C4282-0353-11D1-905F-0000C0CC16BA");
        public static readonly Guid MEDIATYPE_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        public static readonly Guid MEDIASUBTYPE_RGB24 = new Guid("E436EB7D-524F-11CE-9F53-0020AF0BA770");
        public static readonly Guid FORMAT_VideoInfo = new Guid("05589F80-C356-11CE-BF01-00AA0055595A");
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECTDS { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct VIDEOINFOHEADER
    {
        public RECTDS rcSource;
        public RECTDS rcTarget;
        public int dwBitRate;
        public int dwBitErrorRate;
        public long AvgTimePerFrame;
        public BITMAPINFOHEADER bmiHeader;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct AM_MEDIA_TYPE
    {
        public Guid majortype;
        public Guid subtype;
        [MarshalAs(UnmanagedType.Bool)] public bool bFixedSizeSamples;
        [MarshalAs(UnmanagedType.Bool)] public bool bTemporalCompression;
        public int lSampleSize;
        public Guid formattype;
        public IntPtr pUnk;
        public int cbFormat;
        public IntPtr pbFormat;
    }

    // ---------------- COM ----------------

    [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICreateDevEnum
    {
        [PreserveSig] int CreateClassEnumerator([In] ref Guid pType, out IEnumMonikerX ppEnumMoniker, int dwFlags);
    }

    [ComImport, Guid("00000102-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumMonikerX
    {
        [PreserveSig] int Next(int celt,
            [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.Interface, SizeParamIndex = 0)] IMonikerX[] rgelt,
            IntPtr pceltFetched);
        [PreserveSig] int Skip(int celt);
        [PreserveSig] int Reset();
        [PreserveSig] int Clone(out IntPtr ppenum);
    }

    [ComImport, Guid("0000000f-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMonikerX
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load(IntPtr pStm);
        void Save(IntPtr pStm, [MarshalAs(UnmanagedType.Bool)] bool fClearDirty);
        void GetSizeMax(out long pcbSize);
        void BindToObject(IntPtr pbc, IntPtr pmkToLeft, [In] ref Guid riidResult, [MarshalAs(UnmanagedType.Interface)] out object ppvResult);
        void BindToStorage(IntPtr pbc, IntPtr pmkToLeft, [In] ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppvObj);
        [PreserveSig] int Reduce(IntPtr pbc, int dwReduceHowFar, IntPtr ppmkToLeft, out IntPtr ppmkReduced);
        [PreserveSig] int ComposeWith(IntPtr pmkRight, [MarshalAs(UnmanagedType.Bool)] bool fOnlyIfNotGeneric, out IntPtr ppmkComposite);
        [PreserveSig] int EnumMoniker([MarshalAs(UnmanagedType.Bool)] bool fForward, out IntPtr ppenumMoniker);
        [PreserveSig] int IsEqual(IntPtr pmkOtherMoniker);
        [PreserveSig] int Hash(out int pdwHash);
        [PreserveSig] int IsRunning(IntPtr pbc, IntPtr pmkToLeft, IntPtr pmkNewlyRunning);
        [PreserveSig] int GetTimeOfLastChange(IntPtr pbc, IntPtr pmkToLeft, out long pFileTime);
        [PreserveSig] int Inverse(out IntPtr ppmk);
        [PreserveSig] int CommonPrefixWith(IntPtr pmkOther, out IntPtr ppmkPrefix);
        [PreserveSig] int RelativePathTo(IntPtr pmkOther, out IntPtr ppmkRelPath);
        [PreserveSig] int GetDisplayName(IntPtr pbc, IntPtr pmkToLeft, [MarshalAs(UnmanagedType.LPWStr)] out string ppszDisplayName);
        [PreserveSig] int ParseDisplayName(IntPtr pbc, IntPtr pmkToLeft, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, out int pchEaten, out IntPtr ppmkOut);
        [PreserveSig] int IsSystemMoniker(out int pdwMksys);
    }

    [ComImport, Guid("55272A00-42CB-11CE-8135-00AA004BB851"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyBagX
    {
        [PreserveSig] int Read([MarshalAs(UnmanagedType.LPWStr)] string pszPropName,
            [MarshalAs(UnmanagedType.Struct)] out object pVar, IntPtr pErrorLog);
    }

    [ComImport, Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IBaseFilter
    {
        [PreserveSig] int GetClassID(out Guid pClassID);
        [PreserveSig] int Stop();
        [PreserveSig] int Pause();
        [PreserveSig] int Run(long tStart);
        [PreserveSig] int GetState(int dwMilliSecsTimeout, out int filtState);
        [PreserveSig] int SetSyncSource(IntPtr pClock);
        [PreserveSig] int GetSyncSource(out IntPtr pClock);
        [PreserveSig] int EnumPins(out IntPtr ppEnum);
        [PreserveSig] int FindPin([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr ppPin);
        [PreserveSig] int QueryFilterInfo(IntPtr pInfo);
        [PreserveSig] int JoinFilterGraph(IntPtr pGraph, [MarshalAs(UnmanagedType.LPWStr)] string pName);
        [PreserveSig] int QueryVendorInfo([MarshalAs(UnmanagedType.LPWStr)] out string pVendorInfo);
    }

    [ComImport, Guid("56A868A9-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IGraphBuilder
    {
        [PreserveSig] int AddFilter(IBaseFilter pFilter, [MarshalAs(UnmanagedType.LPWStr)] string pName);
        [PreserveSig] int RemoveFilter(IBaseFilter pFilter);
        [PreserveSig] int EnumFilters(out IntPtr ppEnum);
        [PreserveSig] int FindFilterByName([MarshalAs(UnmanagedType.LPWStr)] string pName, out IBaseFilter ppFilter);
        [PreserveSig] int ConnectDirect(IntPtr ppinOut, IntPtr ppinIn, IntPtr pmt);
        [PreserveSig] int Reconnect(IntPtr ppin);
        [PreserveSig] int Disconnect(IntPtr ppin);
        [PreserveSig] int SetDefaultSyncSource();
        [PreserveSig] int Connect(IntPtr ppinOut, IntPtr ppinIn);
        [PreserveSig] int Render(IntPtr ppinOut);
        [PreserveSig] int RenderFile([MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFile);
        [PreserveSig] int AddSourceFilter([MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFileName, [MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFilterName, out IBaseFilter ppFilter);
        [PreserveSig] int SetLogFile(IntPtr hFile);
        [PreserveSig] int Abort();
        [PreserveSig] int ShouldOperationContinue();
    }

    [ComImport, Guid("93E5A4E0-2D50-11D2-ABFA-00A0C9C6E38D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICaptureGraphBuilder2
    {
        [PreserveSig] int SetFiltergraph(IGraphBuilder pfg);
        [PreserveSig] int GetFiltergraph(out IGraphBuilder ppfg);
        [PreserveSig] int SetOutputFileName([In] ref Guid pType, [MarshalAs(UnmanagedType.LPWStr)] string lpstrFile, out IBaseFilter ppf, out IntPtr ppSink);
        [PreserveSig] int FindInterface([In] ref Guid pCategory, [In] ref Guid pType, IBaseFilter pf, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppint);
        [PreserveSig] int RenderStream([In] ref Guid pCategory, [In] ref Guid pType,
            [MarshalAs(UnmanagedType.IUnknown)] object pSource, IBaseFilter pfCompressor, IBaseFilter pfRenderer);
    }

    [ComImport, Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMediaControl
    {
        [PreserveSig] int GetTypeInfoCount(out int pctinfo);
        [PreserveSig] int GetTypeInfo(int iTInfo, int lcid, out IntPtr ppTInfo);
        [PreserveSig] int GetIDsOfNames([In] ref Guid riid, [MarshalAs(UnmanagedType.LPWStr)] string[] rgszNames, int cNames, int lcid, out int rgDispId);
        [PreserveSig] int Invoke(int dispIdMember, [In] ref Guid riid, int lcid, short wFlags, IntPtr pDispParams, IntPtr pVarResult, IntPtr pExcepInfo, out int puArgErr);
        [PreserveSig] int Run();
        [PreserveSig] int Pause();
        [PreserveSig] int Stop();
        [PreserveSig] int GetState(int msTimeout, out int pfs);
    }

    [ComImport, Guid("6B652FFF-11FE-4FCE-92AD-0266B5D7C78F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISampleGrabber
    {
        [PreserveSig] int SetOneShot([MarshalAs(UnmanagedType.Bool)] bool oneShot);
        [PreserveSig] int SetMediaType(ref AM_MEDIA_TYPE pType);
        [PreserveSig] int GetConnectedMediaType(out AM_MEDIA_TYPE pType);
        [PreserveSig] int SetBufferSamples([MarshalAs(UnmanagedType.Bool)] bool bufferThem);
        [PreserveSig] int GetCurrentBuffer(ref int pBufferSize, IntPtr pBuffer);
        [PreserveSig] int GetCurrentSample(out IntPtr ppSample);
        [PreserveSig] int SetCallback(IntPtr pCallback, int methodToCall);
        [PreserveSig] int GetCallback(out IntPtr ppCallback);
    }

    // ---------------- devices ----------------

    internal sealed class CameraDevice
    {
        public string Name;
        public string DevicePath;
        public string DisplayName;
        public override string ToString() { return Name; }
    }

    internal static class DsCamera
    {
        public static List<CameraDevice> Enumerate()
        {
            List<CameraDevice> list = new List<CameraDevice>();
            object enumObj = null;
            IEnumMonikerX enumMon = null;
            try
            {
                enumObj = Activator.CreateInstance(Type.GetTypeFromCLSID(DsGuid.CLSID_SystemDeviceEnum));
                ICreateDevEnum devEnum = (ICreateDevEnum)enumObj;
                Guid cat = DsGuid.CATEGORY_VideoInputDevice;
                int hr = devEnum.CreateClassEnumerator(ref cat, out enumMon, 0);
                if (hr != 0 || enumMon == null) return list;

                IMonikerX[] buffer = new IMonikerX[1];
                while (enumMon.Next(1, buffer, IntPtr.Zero) == 0 && buffer[0] != null)
                {
                    IMonikerX mon = buffer[0];
                    CameraDevice dev = new CameraDevice();
                    dev.Name = "未命名摄像头";
                    try
                    {
                        Guid iidBag = DsGuid.IID_IPropertyBag;
                        object bagObj = null;
                        mon.BindToStorage(IntPtr.Zero, IntPtr.Zero, ref iidBag, out bagObj);
                        if (bagObj != null)
                        {
                            IPropertyBagX bag = (IPropertyBagX)bagObj;
                            dev.Name = ReadProp(bag, "FriendlyName", dev.Name);
                            dev.DevicePath = ReadProp(bag, "DevicePath", "");
                            Marshal.ReleaseComObject(bagObj);
                        }
                        string display;
                        if (mon.GetDisplayName(IntPtr.Zero, IntPtr.Zero, out display) == 0) dev.DisplayName = display;
                        else dev.DisplayName = dev.Name;
                    }
                    catch (Exception) { }
                    if (dev.DevicePath == null) dev.DevicePath = "";
                    if (dev.DisplayName == null) dev.DisplayName = dev.Name;
                    AddUnique(list, dev);
                    try { Marshal.ReleaseComObject(mon); } catch { }
                    buffer[0] = null;
                }
            }
            catch (Exception) { }
            finally
            {
                if (enumMon != null) { try { Marshal.ReleaseComObject(enumMon); } catch { } }
                if (enumObj != null) { try { Marshal.ReleaseComObject(enumObj); } catch { } }
            }
            return list;
        }

        private static void AddUnique(List<CameraDevice> list, CameraDevice dev)
        {
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].DevicePath, dev.DevicePath, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(dev);
        }

        private static string ReadProp(IPropertyBagX bag, string name, string fallback)
        {
            try
            {
                object v;
                if (bag.Read(name, out v, IntPtr.Zero) == 0 && v != null)
                {
                    string s = v as string;
                    if (s != null && s.Length > 0) return s;
                }
            }
            catch { }
            return fallback;
        }

        // Re-enumerates and returns a fresh moniker for the wanted device (monikers are not kept alive).
        public static IMonikerX Find(string devicePath, string friendlyName)
        {
            object enumObj = null;
            IEnumMonikerX enumMon = null;
            try
            {
                enumObj = Activator.CreateInstance(Type.GetTypeFromCLSID(DsGuid.CLSID_SystemDeviceEnum));
                ICreateDevEnum devEnum = (ICreateDevEnum)enumObj;
                Guid cat = DsGuid.CATEGORY_VideoInputDevice;
                int hr = devEnum.CreateClassEnumerator(ref cat, out enumMon, 0);
                if (hr != 0 || enumMon == null) return null;

                IMonikerX[] buffer = new IMonikerX[1];
                while (enumMon.Next(1, buffer, IntPtr.Zero) == 0 && buffer[0] != null)
                {
                    IMonikerX mon = buffer[0];
                    buffer[0] = null;
                    string path = "", name = "";
                    try
                    {
                        Guid iidBag = DsGuid.IID_IPropertyBag;
                        object bagObj = null;
                        mon.BindToStorage(IntPtr.Zero, IntPtr.Zero, ref iidBag, out bagObj);
                        if (bagObj != null)
                        {
                            IPropertyBagX bag = (IPropertyBagX)bagObj;
                            path = ReadProp(bag, "DevicePath", "");
                            name = ReadProp(bag, "FriendlyName", "");
                            Marshal.ReleaseComObject(bagObj);
                        }
                    }
                    catch { }

                    bool match;
                    if (!string.IsNullOrEmpty(devicePath) && !string.IsNullOrEmpty(path))
                        match = string.Equals(devicePath, path, StringComparison.OrdinalIgnoreCase);
                    else
                        match = !string.IsNullOrEmpty(friendlyName) && string.Equals(friendlyName, name, StringComparison.OrdinalIgnoreCase);

                    if (match) return mon;
                    try { Marshal.ReleaseComObject(mon); } catch { }
                }
            }
            catch (Exception) { }
            finally
            {
                if (enumMon != null) { try { Marshal.ReleaseComObject(enumMon); } catch { } }
                if (enumObj != null) { try { Marshal.ReleaseComObject(enumObj); } catch { } }
            }
            return null;
        }
    }

    // ---------------- graph ----------------

    internal sealed class DeviceGraph : IDisposable
    {
        private IGraphBuilder _graph;
        private ICaptureGraphBuilder2 _builder;
        private IBaseFilter _cap;
        private IBaseFilter _grabberFilter;
        private IBaseFilter _nullFilter;
        private ISampleGrabber _grabber;
        private IMediaControl _control;
        private IntPtr _buf;
        private int _bufSize;
        private Bitmap _frame;
        private bool _disposed;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int Stride { get; private set; }
        public int FrameCount;
        public string Format = "";
        public bool Running { get; private set; }
        public bool HasPreview { get { return _grabber != null; } }

        public static DeviceGraph OpenPreview(CameraDevice dev, out string error)
        {
            string err = null;
            int[][] sizes = new int[][] { new int[] { 640, 480 }, new int[] { 1280, 720 }, new int[] { 0, 0 } };
            for (int i = 0; i < sizes.Length; i++)
            {
                DeviceGraph g = Open(dev, true, sizes[i][0], sizes[i][1], out err);
                if (g != null) { error = null; return g; }
            }
            error = err;
            return null;
        }

        private static DeviceGraph Open(CameraDevice dev, bool withPreview, int w, int h, out string error)
        {
            DeviceGraph g = new DeviceGraph();
            error = null;
            IMonikerX mon = null;
            try
            {
                mon = DsCamera.Find(dev.DevicePath, dev.Name);
                if (mon == null) { error = "找不到该摄像头设备（可能已拔出）"; return null; }

                object graphObj = Activator.CreateInstance(Type.GetTypeFromCLSID(DsGuid.CLSID_FilterGraph));
                g._graph = (IGraphBuilder)graphObj;
                object builderObj = Activator.CreateInstance(Type.GetTypeFromCLSID(DsGuid.CLSID_CaptureGraphBuilder2));
                g._builder = (ICaptureGraphBuilder2)builderObj;
                if (g._builder.SetFiltergraph(g._graph) < 0) { error = "SetFiltergraph 失败"; g.Dispose(); return null; }

                Guid iidBase = DsGuid.IID_IBaseFilter;
                object capObj;
                mon.BindToObject(IntPtr.Zero, IntPtr.Zero, ref iidBase, out capObj);
                g._cap = (IBaseFilter)capObj;
                if (g._cap == null) { error = "打开摄像头失败（设备被占用或驱动异常）"; g.Dispose(); return null; }
                g._graph.AddFilter(g._cap, "capture");

                if (withPreview)
                {
                    g._grabberFilter = NewFilter(DsGuid.CLSID_SampleGrabber);
                    if (g._grabberFilter == null) { error = "SampleGrabber 不可用"; g.Dispose(); return null; }
                    g._graph.AddFilter(g._grabberFilter, "grabber");
                    g._grabber = (ISampleGrabber)g._grabberFilter;
                    if (w > 0 && h > 0) SetGrabberType(g._grabber, w, h);
                    g._grabber.SetBufferSamples(true);
                }

                g._nullFilter = NewFilter(DsGuid.CLSID_NullRenderer);
                if (g._nullFilter == null) { error = "NullRenderer 不可用"; g.Dispose(); return null; }
                g._graph.AddFilter(g._nullFilter, "null");

                Guid catCapture = DsGuid.PIN_CATEGORY_CAPTURE;
                Guid catPreview = DsGuid.PIN_CATEGORY_PREVIEW;
                Guid mtVideo = DsGuid.MEDIATYPE_Video;
                int hr = g._builder.RenderStream(ref catCapture, ref mtVideo, g._cap, g._grabberFilter, g._nullFilter);
                if (hr < 0)
                    hr = g._builder.RenderStream(ref catPreview, ref mtVideo, g._cap, g._grabberFilter, g._nullFilter);
                if (hr < 0)
                {
                    error = string.Format("连接摄像头引脚失败 (0x{0:X8})", hr);
                    g.Dispose();
                    return null;
                }

                g._control = (IMediaControl)g._graph;
                hr = g._control.Run();
                if (hr < 0) { error = string.Format("启动采集失败 (0x{0:X8})", hr); g.Dispose(); return null; }

                if (withPreview) g.ReadConnectedFormat();

                int state;
                g.Running = (g._cap.GetState(0, out state) >= 0 && state == 2);
                if (!g.Running)
                {
                    // Not fatal: some drivers report intermediate state right after Run.
                    error = "采集状态未就绪";
                }
                return g;
            }
            catch (COMException ex)
            {
                error = "COM 错误 0x" + ex.ErrorCode.ToString("X8") + " " + ex.Message;
                g.Dispose();
                return null;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                g.Dispose();
                return null;
            }
            finally
            {
                if (mon != null) { try { Marshal.ReleaseComObject(mon); } catch { } }
            }
        }

        private static IBaseFilter NewFilter(Guid clsid)
        {
            try
            {
                object o = Activator.CreateInstance(Type.GetTypeFromCLSID(clsid));
                return (IBaseFilter)o;
            }
            catch { return null; }
        }

        private static void SetGrabberType(ISampleGrabber sg, int w, int h)
        {
            AM_MEDIA_TYPE mt = new AM_MEDIA_TYPE();
            mt.majortype = DsGuid.MEDIATYPE_Video;
            mt.subtype = DsGuid.MEDIASUBTYPE_RGB24;
            mt.formattype = DsGuid.FORMAT_VideoInfo;
            mt.bFixedSizeSamples = true;
            mt.bTemporalCompression = false;
            mt.lSampleSize = w * h * 3;
            int vihSize = Marshal.SizeOf(typeof(VIDEOINFOHEADER));
            mt.pbFormat = Marshal.AllocHGlobal(vihSize);
            mt.cbFormat = vihSize;
            VIDEOINFOHEADER vih = new VIDEOINFOHEADER();
            vih.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            vih.bmiHeader.biWidth = w;
            vih.bmiHeader.biHeight = h;
            vih.bmiHeader.biPlanes = 1;
            vih.bmiHeader.biBitCount = 24;
            vih.bmiHeader.biCompression = 0;
            vih.bmiHeader.biSizeImage = w * h * 3;
            Marshal.StructureToPtr(vih, mt.pbFormat, false);
            try { sg.SetMediaType(ref mt); }
            finally { Marshal.FreeHGlobal(mt.pbFormat); }
        }

        private void ReadConnectedFormat()
        {
            AM_MEDIA_TYPE mt;
            if (_grabber.GetConnectedMediaType(out mt) != 0) return;
            try
            {
                if (mt.pbFormat != IntPtr.Zero && mt.cbFormat >= Marshal.SizeOf(typeof(VIDEOINFOHEADER)))
                {
                    VIDEOINFOHEADER vih = (VIDEOINFOHEADER)Marshal.PtrToStructure(mt.pbFormat, typeof(VIDEOINFOHEADER));
                    Width = vih.bmiHeader.biWidth;
                    Height = Math.Abs(vih.bmiHeader.biHeight);
                    Stride = ((Width * vih.bmiHeader.biBitCount + 31) / 32) * 4;
                    Format = string.Format("{0}x{1} {2}bpp", Width, Height, vih.bmiHeader.biBitCount);
                }
            }
            finally
            {
                if (mt.pbFormat != IntPtr.Zero) Marshal.FreeCoTaskMem(mt.pbFormat);
                if (mt.pUnk != IntPtr.Zero) Marshal.Release(mt.pUnk);
            }
        }

        public bool Grab(out int copied)
        {
            copied = 0;
            if (_grabber == null || Width <= 0) return false;
            int size = 0;
            _grabber.GetCurrentBuffer(ref size, IntPtr.Zero);
            if (size <= 0) return false;
            if (_buf == IntPtr.Zero || _bufSize < size)
            {
                if (_buf != IntPtr.Zero) Marshal.FreeHGlobal(_buf);
                _buf = Marshal.AllocHGlobal(size);
                _bufSize = size;
            }
            int n = size;
            if (_grabber.GetCurrentBuffer(ref n, _buf) != 0) return false;
            if (n < Height * Stride) return false;
            copied = n;
            FrameCount++;
            return true;
        }

        public Bitmap Frame()
        {
            return _frame;
        }

        // Render the latest sample into an existing 24bpp bitmap (bottom-up DIB copy, reused allocation).
        public void Blit()
        {
            if (_buf == IntPtr.Zero || Width <= 0 || Height <= 0) return;
            if (_frame == null || _frame.Width != Width || _frame.Height != Height)
            {
                if (_frame != null) _frame.Dispose();
                _frame = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
            }
            Rectangle rect = new Rectangle(0, 0, Width, Height);
            BitmapData bd = _frame.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int dstStride = bd.Stride;
                for (int y = 0; y < Height; y++)
                {
                    // DirectShow RGB24 buffers are bottom-up.
                    IntPtr src = new IntPtr(_buf.ToInt64() + (long)(Height - 1 - y) * Stride);
                    IntPtr dst = new IntPtr(bd.Scan0.ToInt64() + (long)y * dstStride);
                    CopyRow(src, dst, Math.Min(Stride, dstStride));
                }
            }
            finally { _frame.UnlockBits(bd); }
        }

        private static void CopyRow(IntPtr src, IntPtr dst, int bytes)
        {
            // simple chunked copy
            int offset = 0;
            while (bytes - offset >= 8) { Marshal.WriteInt64(dst, offset, Marshal.ReadInt64(src, offset)); offset += 8; }
            while (offset < bytes) { Marshal.WriteByte(dst, offset, Marshal.ReadByte(src, offset)); offset++; }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { if (_control != null) _control.Stop(); } catch { }
            Release(ref _control);
            Release(ref _grabber);
            Release(ref _grabberFilter);
            Release(ref _nullFilter);
            Release(ref _cap);
            Release(ref _builder);
            Release(ref _graph);
            if (_buf != IntPtr.Zero) { try { Marshal.FreeHGlobal(_buf); } catch { } _buf = IntPtr.Zero; }
            if (_frame != null) { try { _frame.Dispose(); } catch { } _frame = null; }
        }

        private static void Release<T>(ref T obj) where T : class
        {
            if (obj == null) return;
            try { if (Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj); } catch { }
            obj = null;
        }
    }
}
