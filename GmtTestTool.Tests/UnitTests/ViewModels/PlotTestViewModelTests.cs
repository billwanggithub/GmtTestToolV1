using FluentAssertions;
using GmtTestTool.Services;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.ViewModels;
using Moq;
using ScottPlot;
using System.Threading.Tasks;
using Xunit;

namespace GmtTestTool.Tests.UnitTests.ViewModels
{
    public class PlotTestViewModelTests
    {
        private readonly Mock<IPlotService> _mockPlotService;
        private readonly Mock<ILogger> _mockLogger;
        private readonly Mock<IDecimationService> _mockDecimationService;
        private readonly PlotViewModel _plotVM;
        private readonly PlotBatchUpdateDemoViewModel _batchDemoVM;

        public PlotTestViewModelTests()
        {
            _mockPlotService = new Mock<IPlotService>();
            _mockLogger = new Mock<ILogger>();
            _mockDecimationService = new Mock<IDecimationService>();

            // Instantiate dependencies (Concrete ViewModels) using Mocks
            // PlotViewModel requires IDecimationService and ILogger
            _plotVM = new PlotViewModel(_mockDecimationService.Object, _mockLogger.Object);

            // PlotBatchUpdateDemoViewModel requires IPlotService and ILogger
            _batchDemoVM = new PlotBatchUpdateDemoViewModel(_mockPlotService.Object, _mockLogger.Object);
        }

        private PlotTestViewModel CreateViewModel()
        {
            return new PlotTestViewModel(_plotVM, _mockPlotService.Object, _batchDemoVM);
        }

        [Fact(DisplayName = "SetupDemo: Should add default signals")]
        public void SetupDemo_ShouldAddSignals()
        {
            // Arrange
            var vm = CreateViewModel();

            // Act
            vm.SetupDemo();

            // Assert
            // Verify that AddSignalAsync was called for the expected constant signals
            // Note: SetupDemo calls StartSimulation which runs a Task.Run, but we just verify the initial Setup calls here.
            _mockPlotService.Verify(s => s.AddSignalAsync(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<string>()), Times.AtLeast(3));
        }

        [Fact(DisplayName = "TestCursorApi: Should call cursor API methods")]
        public async Task TestCursorApi_ShouldCallServiceMethods()
        {
            // Arrange
            var vm = CreateViewModel();

            // Act
            await vm.TestCursorApiCommand.ExecuteAsync(null);

            // Assert
            _mockPlotService.Verify(s => s.SetCursorVisibilityAsync(true), Times.Once);
            _mockPlotService.Verify(s => s.SetCursorPositionAsync(It.IsAny<double>(), It.IsAny<int>()), Times.AtLeast(2));
        }

        [Fact(DisplayName = "TestPrecisionApi: Should set precision")]
        public async Task TestPrecisionApi_ShouldCallSetPrecision()
        {
            // Arrange
            var vm = CreateViewModel();

            // Act
            await vm.TestPrecisionApiCommand.ExecuteAsync(null);

            // Assert
            _mockPlotService.Verify(s => s.SetPrecisionAsync(4, 4, 5, 5), Times.Once);
        }

        [Fact(DisplayName = "Simulation Integration: Start and Stop should not crash")]
        public void SimulationControl_ShouldNotCrash()
        {
            // Arrange
            var vm = CreateViewModel();

            // Act & Assert
            // We can't easily verify the internal loop without exposing private state or waiting for async loop side effects.
            // But we can ensure calling the commands doesn't throw.
            var actStart = () => vm.StartSimulationCommand.Execute(null);
            actStart.Should().NotThrow();

            var actStop = () => vm.StopSimulationCommand.Execute(null);
            actStop.Should().NotThrow();
        }
    }
}
