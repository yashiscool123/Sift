using Sift.Service;

if (args.Contains("--service", StringComparer.OrdinalIgnoreCase))
{
    NativeServiceHost.Run();
    return;
}

Console.WriteLine("Sift Protection Service. Install or remove it from Sift with administrator approval.");
Console.WriteLine("This executable is started by the Windows Service Control Manager with --service.");
