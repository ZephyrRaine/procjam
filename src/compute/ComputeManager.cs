namespace ComputeShader.Compute;

using System.Runtime.InteropServices;
using Godot;
using Godot.Collections;

public class ComputeManager
{
  private const int FRAMES_PER_SYNC = 1;

  public readonly RenderingDevice Rd;
  public readonly Dictionary<int, Rid> RidLookup = [];

  public int Frame { get; private set; }
  public bool JustSynced { get; private set; }

  private readonly List<ComputePipeline> _pipelines = [];

  public ComputeManager()
  {
    Rd = RenderingServer.CreateLocalRenderingDevice();
  }

  public ComputePipeline AddPipeline(string shaderPath, uint xGroups, uint yGroups, uint zGroups)
  {
    var pipeline = new ComputePipeline(this, shaderPath, xGroups, yGroups, zGroups);
    _pipelines.Add(pipeline);
    return pipeline;
  }

  /* This updates all pipelines and runs Submit and Sync from RenderingDevice */
  public void Execute()
  {
    JustSynced = false;
    Frame = (Frame + 1) % FRAMES_PER_SYNC;

    foreach (var pipeline in _pipelines)
    {
      pipeline.Execute();
    }

    if (Frame == FRAMES_PER_SYNC - 1)
    {
      Rd.Submit();
      Rd.Sync();
      JustSynced = true;
    }
  }

  public void UpdateBuffer<T>(int bufferId, T obj) where T : struct => UpdateBuffer(bufferId, ConvertToBytes(obj));

  public void UpdateBuffer<T>(int bufferId, T[] objects) where T : struct => UpdateBuffer(bufferId, ConvertArrayToBytes(objects));

  public void UpdateBuffer<T>(int bufferId, T[] objects, uint offset) where T : struct => UpdateBuffer(bufferId, ConvertArrayToBytes(objects), offset);

  public void UpdateBuffer(int bufferId, byte[] data, uint offset) => Rd.BufferUpdate(RidLookup[bufferId], offset, (uint)data.Length, data);

  public void UpdateBuffer(int bufferId, byte[] data) => Rd.BufferUpdate(RidLookup[bufferId], 0, (uint)data.Length, data);

  public void ClearBuffer(int bufferId, int length) => Rd.BufferClear(RidLookup[bufferId], 0, (uint)length);

  public byte[] GetDataFromBuffer(int bufferId) => Rd.BufferGetData(RidLookup[bufferId], 0);

  public T[] GetDataFromBufferAsArray<T>(int bufferId) where T : struct
  {
    var bytes = Rd.BufferGetData(RidLookup[bufferId], 0);
    var structSize = Marshal.SizeOf<T>();
    if (bytes.Length % structSize != 0)
    {
      throw new ArgumentException("Byte array does not represent a sequence of the given struct type");
    }

    var structCount = bytes.Length / structSize;
    var structArray = new T[structCount];

    var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
    try
    {
      var startPtr = handle.AddrOfPinnedObject();
      for (var i = 0; i < structCount; i++)
      {
        structArray[i] = Marshal.PtrToStructure<T>(startPtr + structSize * i);
      }
    }
    finally
    {
      handle.Free();
    }

    return structArray;
  }

  public T GetDataFromBuffer<T>(int bufferId) where T : struct
  {
    var bytes = Rd.BufferGetData(RidLookup[bufferId], 0);
    var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
    try
    {
      return (T)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(T))!;
    }
    finally
    {
      handle.Free();
    }
  }

  public byte[] GetDataFromBuffer(int bufferId, uint size) => Rd.BufferGetData(RidLookup[bufferId], 0, size);

  public void CleanUp()
  {
    foreach (var pipeline in _pipelines)
    {
      pipeline.CleanUp();
    }

    Rd.Free();
  }

  internal static byte[] ConvertToBytes<T>(T param) where T : struct
  {
    var size = Marshal.SizeOf(param);
    var arr = new byte[size];

    var ptr = Marshal.AllocHGlobal(size);
    Marshal.StructureToPtr(param, ptr, true);
    Marshal.Copy(ptr, arr, 0, size);
    Marshal.FreeHGlobal(ptr);

    return arr;
  }

  internal static byte[] ConvertArrayToBytes<T>(T[] param) where T : struct
  {
    var size = Marshal.SizeOf<T>();
    var arr = new byte[param.Length * size];

    // Pin the array in memory so GC won't move it, then copy
    var pin = GCHandle.Alloc(param, GCHandleType.Pinned);
    var srcPtr = pin.AddrOfPinnedObject();

    Marshal.Copy(srcPtr, arr, 0, arr.Length);

    // Don't forget to unpin when you're done
    pin.Free();

    return arr;
  }
}

public class ComputePipeline
{
  private readonly ComputeManager _manager;
  private readonly Array<RDUniform> _uniforms;
  private Rid _pipeline;
  private Rid _shader;
  private Rid _uniformSet;
  private readonly Array<Rid> _to_free = [];
  private readonly RenderingDevice _rd;

  private readonly uint _xGroups;
  private readonly uint _yGroups;
  private readonly uint _zGroups;

  private bool _isBuilt = false;

  public ComputePipeline(ComputeManager manager, string shaderPath, uint xGroups, uint yGroups, uint zGroups)
  {
    _xGroups = xGroups;
    _yGroups = yGroups;
    _zGroups = zGroups;
    _manager = manager;
    _rd = manager.Rd;
    AddShader(shaderPath);
    _uniforms = [];
  }

  public ComputePipeline StoreAndAddStep<T>(int bufferId, T obj) where T : struct
  {
    _manager.RidLookup[bufferId] = CreateStorageBufferOnRd(ComputeManager.ConvertToBytes(obj));
    return this;
  }

  public ComputePipeline StoreAndAddStep<T>(int bufferId, T[] objects) where T : struct
  {
    _manager.RidLookup[bufferId] = CreateStorageBufferOnRd(ComputeManager.ConvertArrayToBytes(objects));
    return this;
  }

  public ComputePipeline AddStep(int referenceBufferId)
  {
    CreateStorageBufferOnRdWithRid(_manager.RidLookup[referenceBufferId]);
    return this;
  }

  public ComputePipeline Build()
  {
    _uniformSet = _rd.UniformSetCreate(_uniforms, _shader, 0);
    _pipeline = _rd.ComputePipelineCreate(_shader);

    //GD.Print($"Uniform set RID to free : {_uniformSet}");

    //_to_free.Add(_uniformSet);
    //GD.Print($"Pipeline RID to free : {_pipeline}");
    //_to_free.Add(_pipeline);
    _isBuilt = true;
    return this;
  }

  public void Execute()
  {
    if (!_isBuilt)
    {
      throw new Exception("Must call `Build` before executing.");
    }

    var computeList = _rd.ComputeListBegin();
    _rd.ComputeListBindComputePipeline(computeList, _pipeline);
    _rd.ComputeListBindUniformSet(computeList, _uniformSet, 0);
    _rd.ComputeListDispatch(computeList, _xGroups, _yGroups, _zGroups);
    _rd.ComputeListEnd();
  }

  private void AddShader(string shaderPath)
  {
    var compute = GD.Load<RDShaderFile>(shaderPath);
    _shader = _rd.ShaderCreateFromSpirV(compute.GetSpirV());
    // GD.Print($"Shader RID to free : {_shader}");
    _to_free.Add(_shader);
  }

  private Rid CreateStorageBufferOnRd(byte[] bytes)
  {
    var buffer = _rd.StorageBufferCreate((uint)bytes.Length, bytes);
    // GD.Print($"Buffer RID to free : {buffer}");

    _to_free.Add(buffer);

    return CreateStorageBufferOnRdWithRid(buffer);
  }

  private Rid CreateStorageBufferOnRdWithRid(Rid buffer)
  {
    _uniforms.Add(new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = _uniforms.Count,
      _Ids = [buffer]
    });

    return buffer;
  }

  public void CleanUp()
  {
    foreach (var rid in _to_free)
    {
      try
      {
        _rd.FreeRid(rid);
      }
      catch (Exception e)
      {
        //GD.Print($"Not valid RID : {rid} - {e}");
      }
    }
  }
}
