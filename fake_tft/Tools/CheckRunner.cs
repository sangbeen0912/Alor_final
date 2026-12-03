using System;
using System.IO;
using TftPrototype.Verification;

public static class CheckRunner
{
    public static int Main(string[] args)
    {
        try
        {
            string report = AlgorithmChecks.RunAll();
            Console.WriteLine(report);
            if (args.Length > 0) File.WriteAllText(args[0], report);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            if (args.Length > 0) File.WriteAllText(args[0], error.Message);
            return 1;
        }
    }
}
