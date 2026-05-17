using System;
using System.Reflection;
using System.Linq;
using Microsoft.KernelMemory;

class Program {
    static void Main() {
        var askMethods = typeof(IKernelMemory).GetMethods().Where(m => m.Name == "AskAsync");
        foreach(var m in askMethods) {
            Console.WriteLine(m.Name + "(" + string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name)) + ")");
        }
    }
}
