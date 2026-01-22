using FluentAssertions;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace GmtTestTool.Tests.UnitTests.ViewModels
{
    /// <summary>
    /// PenControlViewModel 單元測試
    ///
    /// 測試範圍:
    /// 1. 建構子驗證 (null 參數檢查)
    /// 2. SetEnabledAsync 基本操作
    /// 3. 取消操作行為 (CancellationToken)
    /// 4. 延遲時間精確性
    /// 5. 屬性同步 (Td1Duration, Td2Duration)
    /// </summary>
    public class PenControlViewModelTests
    {
        private readonly GpioPinViewModel _io1Pin;
        private readonly GpioPinViewModel _io2Pin;
        private readonly Mock<ILogger> _mockLogger;

        public PenControlViewModelTests()
        {
            _io1Pin = new GpioPinViewModel(null, null);
            _io2Pin = new GpioPinViewModel(null, null);
            _mockLogger = new Mock<ILogger>();
        }

        [Fact]
        public void Constructor_WithValidParameters_ShouldCreateInstance()
        {
            // Act
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object);

            // Assert
            viewModel.Should().NotBeNull();
            viewModel.Td1Duration.Should().Be(0u);
            viewModel.Td2Duration.Should().Be(0u);
        }

        [Theory]
        [InlineData("io1Pin", null)]
        [InlineData(null, "io2Pin")]
        public void Constructor_WithNullParameters_ShouldThrowArgumentNullException(string? io1Param, string? io2Param)
        {
            // Arrange
            var io1Pin = io1Param == "io1Pin" ? _io1Pin : null;
            var io2Pin = io2Param == "io2Pin" ? _io2Pin : null;

            // Act & Assert
            var act = () => new PenControlViewModel(io1Pin!, io2Pin!, _mockLogger.Object);
            act.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public async Task SetEnabledAsync_EnableTrue_ShouldCompleteWithoutError()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object)
            {
                Td1Duration = 10,
                Td2Duration = 5
            };

            // Act
            var act = () => viewModel.SetEnabledAsync(true);

            // Assert
            await act.Should().NotThrowAsync();
        }

        [Fact]
        public async Task SetEnabledAsync_EnableFalse_ShouldCompleteWithoutError()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object)
            {
                Td1Duration = 10,
                Td2Duration = 5
            };

            // Act
            var act = () => viewModel.SetEnabledAsync(false);

            // Assert
            await act.Should().NotThrowAsync();
        }

        [Fact]
        public async Task SetEnabledAsync_WithCancellation_ShouldCancelOperation()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object)
            {
                Td1Duration = 1000 // Long delay to ensure cancellation
            };

            var cts = new CancellationTokenSource();
            cts.CancelAfter(50); // Cancel quickly

            // Act
            var act = () => viewModel.SetEnabledAsync(true, cts.Token);

            // Assert
            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public async Task SetEnabledAsync_ShouldRespectTimingDelays()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object)
            {
                Td1Duration = 100,
                Td2Duration = 50
            };

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            // Act
            await viewModel.SetEnabledAsync(true);

            // Assert
            stopwatch.Stop();
            // Should take at least Td1Duration (100ms) plus some overhead
            stopwatch.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(90); // Allow some tolerance
        }

        [Fact]
        public void PropertySynchronization_ShouldUpdateCorrectly()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object);

            // Act
            viewModel.Td1Duration = 123u;
            viewModel.Td2Duration = 456u;

            // Assert
            viewModel.Td1Duration.Should().Be(123u);
            viewModel.Td2Duration.Should().Be(456u);
        }

        [Fact]
        public async Task MultipleRapidCalls_ShouldHandleCancellation()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object)
            {
                Td1Duration = 500 // Long delay
            };

            // Act - Start first operation
            var firstTask = viewModel.SetEnabledAsync(true);

            // Immediately start second operation (should cancel first)
            await Task.Delay(10); // Small delay to ensure first operation starts
            var secondTask = viewModel.SetEnabledAsync(false);

            // Wait for second operation to complete
            await secondTask;

            // Assert - First operation should be cancelled
            await firstTask.Awaiting(x => x).Should().ThrowAsync<OperationCanceledException>();
        }

        [Fact]
        public async Task ZeroDurationDelays_ShouldCompleteImmediately()
        {
            // Arrange
            var viewModel = new PenControlViewModel(_io1Pin, _io2Pin, _mockLogger.Object)
            {
                Td1Duration = 0,
                Td2Duration = 0
            };

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            // Act
            await viewModel.SetEnabledAsync(true);

            // Assert
            stopwatch.Stop();
            // Should complete very quickly with zero delays
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(50); // Allow reasonable overhead
        }
    }
}