// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
namespace Mandelhopper.Backends.OpenCl;
// Row batches for one RenderSingle frame. With a zero budget this reproduces
// the original fixed batches and centre-out tile order exactly. With a budget,
// batches grow from the caller's size while dispatches stay under
// budgetMilliseconds: small fixed batches leave the GPU mostly idle on
// expensive scenes, while the 128-row cap and the budget keep every dispatch
// far below the Windows GPU watchdog. Pixels are computed from their absolute
// row, so batch sizes never change the image (verified bit-exact).
internal sealed class DispatchRowSchedule
{
    internal const int MaximumRows=128;
    readonly int first,end,initialRows;readonly bool centerOut;readonly double budget;int rows;
    internal DispatchRowSchedule(int firstRow,int rowCount,int rowsPerDispatch,bool centerOut,double budgetMilliseconds)
    {
        first=firstRow;end=firstRow+rowCount;initialRows=rowsPerDispatch;rows=rowsPerDispatch;this.centerOut=centerOut;budget=budgetMilliseconds;
    }
    internal bool Adaptive=>budget>0;
    internal IEnumerable<(int Row,int Count)> Batches()
    {
        if(!Adaptive)
        {
            int outputHeight=end-first;
            var fixedRows=Enumerable.Range(0,(outputHeight+initialRows-1)/initialRows).Select(n=>first+n*initialRows);
            if(centerOut)fixedRows=fixedRows.OrderBy(row=>Math.Abs(row+Math.Min(initialRows,end-row)*.5-(first+outputHeight*.5)));
            foreach(int row in fixedRows.ToArray())yield return (row,Math.Min(initialRows,end-row));
            yield break;
        }
        if(!centerOut)
        {
            for(int row=first;row<end;){int count=Math.Min(rows,end-row);yield return (row,count);row+=count;}
            yield break;
        }
        // Centre-out with growing batches: middle block first, then alternate below/above.
        int firstCount=Math.Min(rows,end-first),top=first+(end-first-firstCount)/2,bottom=top+firstCount;
        yield return (top,firstCount);
        bool below=true;
        while(top>first||bottom<end)
        {
            if(below&&bottom<end||top<=first){int count=Math.Min(rows,end-bottom);yield return (bottom,count);bottom+=count;}
            else{int count=Math.Min(rows,top-first);top-=count;yield return (top,count);}
            below=!below;
        }
    }
    // A dispatch's wall time is dominated by its slowest pixel until the batch
    // fills the GPU, so it is NOT proportional to the row count (measured: an
    // expensive volume scene takes ~110 ms for 1 row, ~150 ms for 8, ~340 ms
    // for 64). Grow by doubling while under budget, halve only when a dispatch
    // exceeds twice the budget, and never go below the caller's batch.
    internal void Report(int count,double milliseconds)
    {
        if(!Adaptive||count<=0||count<rows)return;// a clipped final batch carries no size information
        if(milliseconds<budget)rows=Math.Min(MaximumRows,rows*2);
        else if(milliseconds>2*budget)rows=Math.Max(initialRows,rows/2);
    }
    internal int CurrentRows=>rows;
}
