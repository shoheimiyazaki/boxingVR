using MiniRing.Motion;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: movesexport <output-directory>");
    return 2;
}

MoveExport.Write(args[0]);
return 0;
