using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._UNEON.StationShift;

[AdminCommand(AdminFlags.Round | AdminFlags.Spawn)]
public sealed partial class UneonStationShiftCommand : LocalizedEntityCommands
{
    [Dependency] private UneonStationShiftSystem _shift = default!;

    public override string Command => "uneonshift";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        switch (args[0])
        {
            case "start":
                shell.WriteLine(Loc.GetString(_shift.StartShift()));
                break;
            case "end":
                shell.WriteLine(Loc.GetString(_shift.EndShift()));
                break;
            case "evac":
                shell.WriteLine(Loc.GetString(_shift.CallEvacuation()));
                break;
            default:
                shell.WriteError(Help);
                break;
        }
    }
}
