using System.IO.Pipes;

namespace BootyByBeighley.Infrastructure.Tests;

public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (!CanReachDefaultDockerEndpoint())
            Skip = "Docker is unavailable. Start Docker to run PostgreSQL integration tests.";
    }

    private static bool CanReachDefaultDockerEndpoint()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOCKER_HOST")))
            return true;

        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var pipe = new NamedPipeClientStream(
                    ".",
                    "docker_engine",
                    PipeDirection.InOut,
                    PipeOptions.Asynchronous);
                pipe.Connect(250);
                return true;
            }
            catch
            {
                return false;
            }
        }

        return File.Exists("/var/run/docker.sock");
    }
}
