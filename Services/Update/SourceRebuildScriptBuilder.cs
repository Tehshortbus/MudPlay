namespace MudPlay.Services.Update;

// The helper a source update (SourceUpdater) leaves running as the client exits: it
// waits for the client to close, which frees the build-output folder the running
// program locks, runs `dotnet build` on the checkout in the running build's own
// configuration into that folder, and starts the build there with the same profile
// and reconnect the swap helper restores. The folder is named outright rather than
// left to the project, whose default carries the target framework and RID: a release
// that moves to a newer .NET would otherwise build beside the running one and start
// the old build again. The source already built in a scratch folder
// before the client exited, so this build only puts the result in place; should it
// fail all the same, the build's output goes in MudPlay-update-failed.log beside the
// program, which the client started next points the player at, and the build that
// was there is started, as it was. It deletes nothing but its own log and itself.
//
// Values come in the environment (SourceUpdater.RebuildStartInfo): MUDPLAY_SRC_PID,
// _ROOT (the checkout), _PROJECT (its MudPlay.csproj), _CONFIG, _OUT (the running
// build's folder, built into), _APPHOST (the
// program to start), _DLL (started with dotnet when there is no apphost), _FAILED
// (the failure log), _PROFILE and _RECONNECT (either may be empty).
public static class SourceRebuildScriptBuilder
{
    public static string BuildPosix() => """
        #!/usr/bin/env bash
        set -u
        PID="${MUDPLAY_SRC_PID:-}"; ROOT="${MUDPLAY_SRC_ROOT:-}"; PROJECT="${MUDPLAY_SRC_PROJECT:-}"
        CONFIG="${MUDPLAY_SRC_CONFIG:-}"; OUT="${MUDPLAY_SRC_OUT:-}"; APPHOST="${MUDPLAY_SRC_APPHOST:-}"
        DLL="${MUDPLAY_SRC_DLL:-}"
        FAILED="${MUDPLAY_SRC_FAILED:-}"; PROFILE="${MUDPLAY_SRC_PROFILE:-}"; RECONNECT="${MUDPLAY_SRC_RECONNECT:-}"
        ARGS=()
        [ -n "$PROFILE" ] && ARGS+=(--profile "$PROFILE")
        [ -n "$RECONNECT" ] && ARGS+=(--reconnect)

        # A value missing: nothing is built or started, since there is no telling which
        # client to wait for or what to start.
        if [ -z "$PID" ] || [ -z "$ROOT" ] || [ -z "$PROJECT" ] || [ -z "$CONFIG" ] || [ -z "$OUT" ] || [ -z "$FAILED" ] \
           || [ ! -f "$PROJECT" ]; then
          rm -f -- "$0"
          exit 2
        fi

        # Wait (bounded ~60s) for the client to exit.
        for _ in $(seq 1 200); do
          kill -0 "$PID" 2>/dev/null || break
          sleep 0.3
        done
        sleep 0.5

        LOG="${0%.sh}.log"
        if ! (cd "$ROOT" && dotnet build "$PROJECT" -c "$CONFIG" -o "$OUT" -nologo) >"$LOG" 2>&1; then
          if [ ! -L "$FAILED" ] && [ ! -d "$FAILED" ]; then
            { printf '[%s] MudPlay brought its source forward, but rebuilding it failed; the build that was there was started again.\n' \
                "$(date '+%F %T')"
              printf 'Rebuild by hand with: dotnet build "%s" -c %s -o "%s"\n\n' "$PROJECT" "$CONFIG" "$OUT"
              tail -n 80 "$LOG"; } >"$FAILED" 2>/dev/null || true
          fi
        fi

        if [ -f "$APPHOST" ] && [ -x "$APPHOST" ]; then
          "$APPHOST" ${ARGS[@]+"${ARGS[@]}"} </dev/null >/dev/null 2>&1 &
        elif [ -f "$DLL" ]; then
          dotnet "$DLL" ${ARGS[@]+"${ARGS[@]}"} </dev/null >/dev/null 2>&1 &
        fi
        rm -f -- "$LOG" "$0"
        """;

    // cmd for Windows. A path from the player's folders is always quoted and never
    // expanded inside a ( ) block, where its ")" would end the block. CRLF line ends:
    // cmd can miss a goto label in an LF-only file.
    public static string BuildWindows() => """
        @echo off
        setlocal
        set "PID=%MUDPLAY_SRC_PID%"
        set "ROOT=%MUDPLAY_SRC_ROOT%"
        set "PROJECT=%MUDPLAY_SRC_PROJECT%"
        set "CONFIG=%MUDPLAY_SRC_CONFIG%"
        set "OUT=%MUDPLAY_SRC_OUT%"
        set "APPHOST=%MUDPLAY_SRC_APPHOST%"
        set "DLL=%MUDPLAY_SRC_DLL%"
        set "FAILED=%MUDPLAY_SRC_FAILED%"
        set "PROFILE=%MUDPLAY_SRC_PROFILE%"
        set "RECONNECT=%MUDPLAY_SRC_RECONNECT%"
        set "ARGS="
        if not "%PROFILE%"=="" set ARGS=--profile "%PROFILE%"
        if not "%RECONNECT%"=="" set ARGS=%ARGS% --reconnect

        rem A value missing: nothing is built or started.
        if not defined PID goto refused
        if not defined ROOT goto refused
        if not defined PROJECT goto refused
        if not defined CONFIG goto refused
        if not defined OUT goto refused
        if not defined FAILED goto refused
        if not exist "%PROJECT%" goto refused

        set "LOG=%~dpn0.log"
        call :waitold
        cd /d "%ROOT%"
        rem call: a dotnet that is a .cmd shim would otherwise end this script.
        call dotnet build "%PROJECT%" -c "%CONFIG%" -o "%OUT%" -nologo >"%LOG%" 2>&1
        if not errorlevel 1 goto launch
        if exist "%FAILED%\" goto launch
        >"%FAILED%" echo [%date% %time%] MudPlay brought its source forward, but rebuilding it failed; the build that was there was started again.
        >>"%FAILED%" echo Rebuild by hand with: dotnet build "%PROJECT%" -c %CONFIG% -o "%OUT%"
        >>"%FAILED%" echo.
        type "%LOG%" >>"%FAILED%" 2>nul

        :launch
        if not exist "%APPHOST%" goto launchdll
        start "" "%APPHOST%" %ARGS%
        goto done
        :launchdll
        if exist "%DLL%" start "" dotnet "%DLL%" %ARGS%
        :done
        if not exist "%LOG%\" del /f /q "%LOG%" >nul 2>&1
        rem Pop the batch context so cmd stops reading this file, then delete it.
        (goto) 2>nul & del "%~f0"

        :refused
        (goto) 2>nul & del "%~f0"

        rem Wait for the client to exit, so the build can write its folder.
        :waitold
        set "TRIES=0"
        :waitoldloop
        tasklist /FI "PID eq %PID%" 2>nul | find "%PID%" >nul
        if errorlevel 1 goto waited
        set /a TRIES+=1
        if %TRIES% geq 90 goto waited
        call :pause
        goto waitoldloop
        :waited
        call :pause
        goto :eof

        rem A second's pause; timeout refuses to run when its input is redirected.
        :pause
        ping -n 2 127.0.0.1 >nul
        goto :eof
        """.ReplaceLineEndings("\r\n");
}
