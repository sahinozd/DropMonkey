using DropMonkey;

// "--export-artwork <repo root>" renders the icons, splash art and screenshots, then exits.
string? export = args.Length == 2 && args[0] == "--export-artwork" ? Path.GetFullPath(args[1]) : null;
using var game = new Game1 { ExportDirectory = export };
game.Run();
