using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AutoWin.DynType;
namespace AutoWin.Display;

public class RunResult
{
    public Guid ResultId { get; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.Now;
    public string Name;
    public readonly DynMember Member;
    public object Result;

    public string Note;
    //[InLineMethodDyn]
    //public void SetAsCurrent()
    //{
    //    RunResult.Current = this;
    //}

    public RunResult(DynMember member, object result, string name = null, string note = null)
    {
        this.Member = member;
        this.Result = result;
        this.Name = string.IsNullOrEmpty(name) ? DateTime.Now.ToLongTimeString() : name;
        this.Note = note;
    }
    public override string ToString()
    {
        return this.Name + " : " + new StringConverter().GetStr(Result);
    }
    public Type ResultType => this.Result?.GetType() ?? typeof(object);
}
