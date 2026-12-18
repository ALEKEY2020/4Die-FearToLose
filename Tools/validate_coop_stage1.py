"""Compila contra las DLL ya instaladas, sin abrir Unity ni restaurar paquetes.

Uso desde la raíz: python Tools/validate_coop_stage1.py
Requiere .NET SDK y los .csproj/DLL locales generados por Unity 6000.6.9f1.
Las salidas quedan en Temp/CoopValidation (ignorado por Git).
No reemplaza el compilador/ILPP ni las pruebas Play Mode de Unity.
"""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Temp/CoopValidation"


def run(args):
    env = os.environ.copy()
    env.update(DOTNET_CLI_HOME=str(OUTPUT / "dotnet-home"),
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    result = subprocess.run(args, cwd=ROOT, env=env, text=True, capture_output=True)
    if result.stdout.strip():
        print(result.stdout.strip())
    if result.stderr.strip():
        print(result.stderr.strip(), file=sys.stderr)
    if result.returncode:
        raise SystemExit(result.returncode)
    return result.stdout


def compile_project(dotnet, compiler, project, output, additional=()):
    xml = ET.parse(ROOT / project).getroot()
    sources = [ROOT / x.attrib["Include"] for x in xml.findall(".//Compile")]
    sources += list(additional)
    references = [ROOT / x.text for x in xml.findall(".//HintPath")]
    for x in xml.findall(".//ProjectReference"):
        name = Path(x.attrib["Include"]).stem
        references.append(OUTPUT / "Assembly-CSharp.dll" if name == "Assembly-CSharp"
                          else ROOT / "Library/ScriptAssemblies" / (name + ".dll"))
    missing = [str(p) for p in sources + references if not p.exists()]
    if missing:
        raise SystemExit("Faltan archivos locales; abre Unity para generarlos:\n" + "\n".join(missing))
    constants = xml.findtext(".//DefineConstants", "")
    args = ["/nologo", "/target:library", "/langversion:9.0", "/nostdlib+",
            "/out:" + str(output), "/define:" + constants]
    args += ["/reference:" + str(p) for p in dict.fromkeys(references)]
    args += [str(p) for p in dict.fromkeys(sources)]
    response = OUTPUT / (output.stem + ".rsp")
    response.write_text("\n".join('"' + a + '"' for a in args), encoding="utf-8")
    run([dotnet, str(compiler), "/noconfig", "@" + str(response)])
    print("PASS: compilación C# de", project)


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    dotnet = shutil.which("dotnet")
    if not dotnet:
        raise SystemExit("No se encontró dotnet SDK.")
    sdk_lines = run([dotnet, "--list-sdks"]).strip().splitlines()
    version, location = sdk_lines[-1].split(" ", 1)
    sdk = Path(location.strip("[]")) / version
    compiler = sdk / "Roslyn/bincore/csc.dll"
    # Tras integrar otra rama, los .csproj pueden no incluir los scripts nuevos
    # hasta abrir Unity. _Project no tiene asmdefs: separar por carpetas Editor
    # permite comprobar también esos scripts sin regenerar archivos del proyecto.
    project_sources = list((ROOT / "Assets/_Project").rglob("*.cs"))
    runtime_sources = [p for p in project_sources
                       if "Editor" not in p.relative_to(ROOT / "Assets").parts]
    compile_project(dotnet, compiler, "Assembly-CSharp.csproj", OUTPUT / "Assembly-CSharp.dll", runtime_sources)
    editor_sources = [p for p in project_sources
                      if "Editor" in p.relative_to(ROOT / "Assets").parts]
    compile_project(dotnet, compiler, "Assembly-CSharp-Editor.csproj", OUTPUT / "Assembly-CSharp-Editor.dll", editor_sources)

    packs = sdk.parent.parent / "packs/Microsoft.NETCore.App.Ref"
    pack = sorted(packs.iterdir())[-1]
    framework = sorted((pack / "ref").iterdir())[-1]
    checks = OUTPUT / "LobbyChecks.dll"
    args = ["/nologo", "/target:exe", "/langversion:9.0", "/nostdlib+", "/out:" + str(checks)]
    args += ["/reference:" + str(p) for p in framework.glob("*.dll")]
    args += [str(ROOT / p) for p in (
        "Assets/_Project/Multiplayer/Runtime/CoopLobbyState.cs",
        "Assets/_Project/Multiplayer/Runtime/CoopAvatarSpawnRules.cs",
        "Assets/_Project/Multiplayer/Runtime/CoopMovementRules.cs",
        "Assets/_Project/Multiplayer/Runtime/CoopAnimationRules.cs",
        "Assets/_Project/Multiplayer/Runtime/CoopHealthRules.cs",
        "Assets/_Project/Multiplayer/Runtime/CoopGuardianRules.cs",
        "Tests/CoopLobbyStateChecks.cs", "Tests/CoopAvatarSpawnChecks.cs", "Tests/CoopMovementChecks.cs",
        "Tests/CoopAnimationChecks.cs", "Tests/CoopHealthChecks.cs", "Tests/CoopGuardianChecks.cs")]
    response = OUTPUT / "LobbyChecks.rsp"
    response.write_text("\n".join('"' + a + '"' for a in args), encoding="utf-8")
    run([dotnet, str(compiler), "@" + str(response)])
    (OUTPUT / "LobbyChecks.runtimeconfig.json").write_text(json.dumps({"runtimeOptions": {
        "tfm": framework.name, "framework": {"name": "Microsoft.NETCore.App", "version": pack.name}}}))
    run([dotnet, str(checks)])


if __name__ == "__main__":
    main()
