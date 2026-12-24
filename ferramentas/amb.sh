# environment of the portable .NET SDK, when there is one beside the project (source it); else the dotnet on PATH
R="$(cd "$(dirname "${BASH_SOURCE[0]:-$0}")/../.." && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
if [ -x "$R/_ferramentas/dotnet-linux/dotnet" ]; then
  export DOTNET_ROOT="$R/_ferramentas/dotnet-linux" NUGET_PACKAGES="$R/_ferramentas/nuget-pacotes"
  export PATH="$DOTNET_ROOT:$PATH"
fi
