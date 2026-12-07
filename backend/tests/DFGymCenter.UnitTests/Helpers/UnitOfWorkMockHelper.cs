using System.Data;
using DFGymCenter.Domain.Interfaces;
using Moq;

namespace DFGymCenter.UnitTests.Helpers;

internal static class UnitOfWorkMockHelper
{
    public static Mock<IUnitOfWork> Create()
    {
        var mock = new Mock<IUnitOfWork>();

        mock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        mock.Setup(u => u.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<IsolationLevel>(),
                It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, IsolationLevel, CancellationToken>(
                (action, _, ct) => action(ct));

        return mock;
    }

    public static void SetupTransactionResult<T>(this Mock<IUnitOfWork> mock)
    {
        mock.Setup(u => u.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<T>>>(),
                It.IsAny<IsolationLevel>(),
                It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<T>>, IsolationLevel, CancellationToken>(
                (action, _, ct) => action(ct));
    }
}
