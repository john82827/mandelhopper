// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Grasshopper;
/// <summary>One worker-owned BGRA buffer. Published snapshots are immutable.</summary>
internal sealed class PreviewTileAccumulator{
 readonly byte[] pixels;readonly bool[] covered;internal int Width{get;}internal int Height{get;}internal int CompletedRows{get;private set;}
 internal PreviewTileAccumulator(int width,int height,byte[]? backdrop=null,int oldWidth=0,int oldHeight=0){Width=width;Height=height;pixels=new byte[checked(width*height*4)];covered=new bool[height];if(backdrop is null||oldWidth<=0||oldHeight<=0||backdrop.Length!=oldWidth*oldHeight*4)return;for(int y=0;y<height;y++)for(int x=0;x<width;x++){int source=(Math.Min(oldHeight-1,(int)((long)y*oldHeight/height))*oldWidth+Math.Min(oldWidth-1,(int)((long)x*oldWidth/width)))*4;Array.Copy(backdrop,source,pixels,(y*width+x)*4,4);}}
 internal void Add(int firstRow,int rows,byte[] bgra){if(firstRow<0||rows<1||firstRow>Height-rows||bgra.Length!=Width*rows*4)throw new ArgumentException("Invalid preview tile.");Array.Copy(bgra,0,pixels,firstRow*Width*4,bgra.Length);for(int y=firstRow;y<firstRow+rows;y++)if(!covered[y]){covered[y]=true;CompletedRows++;}}
 internal byte[] Snapshot()=>(byte[])pixels.Clone();
}
