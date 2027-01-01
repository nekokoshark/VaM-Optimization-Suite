using System;
namespace VaM.Performance
{
 public static class CullingRules
 {
  public static bool ShouldBuild(long builtEpoch,long epoch,int builtCount,int count,bool trackedSource)
  {return !trackedSource||builtEpoch!=epoch||builtCount!=count;}
  public static bool CanRestore(object current,object candidate){return ReferenceEquals(current,candidate);}
  public static bool Compatible(string shaderName,string expected,int originalKernelId,int candidateKernelId,int count)
  {return shaderName==expected&&originalKernelId==candidateKernelId&&count>=32;}
 }
}
