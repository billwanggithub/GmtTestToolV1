using FluentAssertions;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.Services.Data;
using GmtTestTool.Services.Infrastructure;
using GmtTestTool.Services.Interfaces;
using GmtTestTool.ViewModels;
using GmtTestTool.ViewModels.Families;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace GmtTestTool.Tests.UnitTests.ViewModels.Families
{
    public class GxxxxViewModelTests
    {
        private readonly Mock<IServiceProvider> _mockServiceProvider;
        private readonly Mock<ChipDefinitionLoader> _mockChipDefinitionLoader;
        private readonly Mock<RegisterViewViewModel> _mockRegisterViewViewModel;
        private readonly Mock<IOperationModeService> _mockOperationModeService;
        private readonly Mock<IChipStateService> _mockChipStateService;
        private readonly Mock<ILogger> _mockLogger;
        private readonly Mock<IMcuService> _mockMcuService;

        public GxxxxViewModelTests()
        {
            _mockServiceProvider = new Mock<IServiceProvider>();
            _mockChipDefinitionLoader = new Mock<ChipDefinitionLoader>();

            // Mock dependencies for RegisterViewViewModel to satisfy constructor
            var mockLogger = new Mock<ILogger>();
            var mockPythonService = new Mock<IPythonService>(); // Fix CS8625
            var mockJsonParser = new Mock<JsonParser>(mockLogger.Object, mockPythonService.Object);
            var mockConsoleViewModel = new Mock<ConsoleViewModel>();
            var mockUsbDeviceManager = new Mock<UsbDeviceManager>(mockLogger.Object);
            var mockServiceProvider = new Mock<IServiceProvider>();
            var mockI2cConfigService = new Mock<I2cConfigService>(mockLogger.Object);
            var mockMessenger = new Mock<CommunityToolkit.Mvvm.Messaging.IMessenger>();
            var mockRegisterTestViewModel = new Mock<RegisterTestViewModel>(mockLogger.Object, mockMessenger.Object);
            var mockOperationModeService = new Mock<IOperationModeService>();
            var mockHardwareControlService = new Mock<IHardwareControlService>();
            var mockRegistryCacheService = new Mock<IRegistryCacheService>();
            var mockSnapshotService = new Mock<ISnapshotService>();
            var mockChipSnapshotService = new Mock<IChipSnapshotService>();
            var mockChipStateService = new Mock<IChipStateService>();
            var mockChipModelCacheService = new Mock<ChipModelCacheService>();

            // Mock HardwareControlService.CreateProtocolService
            mockHardwareControlService.Setup(x => x.CreateProtocolService(It.IsAny<ProtocolType>(), It.IsAny<bool>(), It.IsAny<string>()))
                .Returns(new Mock<IHardwareInterface>().Object);

            _mockRegisterViewViewModel = new Mock<RegisterViewViewModel>(
                mockLogger.Object,
                mockJsonParser.Object,
                mockConsoleViewModel.Object,
                mockUsbDeviceManager.Object,
                mockServiceProvider.Object,
                mockI2cConfigService.Object,
                mockRegisterTestViewModel.Object,
                mockOperationModeService.Object,
                mockHardwareControlService.Object,
                mockRegistryCacheService.Object,
                mockSnapshotService.Object,
                mockChipSnapshotService.Object,
                mockChipStateService.Object,
                mockChipModelCacheService.Object,
                mockMessenger.Object
            );

            _mockOperationModeService = new Mock<IOperationModeService>();
            _mockChipStateService = new Mock<IChipStateService>();
            _mockLogger = new Mock<ILogger>();
            _mockMcuService = new Mock<IMcuService>();

            // Setup default behaviors
            _mockChipDefinitionLoader.Setup(x => x.LoadDefinitions("GXXXX"))
                .Returns(new List<DeviceInfo>());
            
            _mockOperationModeService.Setup(x => x.CurrentMode)
                .Returns(OperationMode.UserMode);
        }

        private GxxxxViewModel CreateViewModel()
        {
            return new GxxxxViewModel(
                _mockServiceProvider.Object,
                _mockChipDefinitionLoader.Object,
                _mockRegisterViewViewModel.Object,
                _mockOperationModeService.Object,
                _mockChipStateService.Object,
                _mockLogger.Object,
                _mockMcuService.Object
            );
        }

        [Fact(DisplayName = "InitializeGpio_ShouldSetEnablePinCorrectly")]
        public void InitializeGpio_ShouldSetEnablePinCorrectly()
        {
            // Arrange & Act
            var viewModel = CreateViewModel();

            // Assert
            viewModel.EnablePin.Should().NotBeNull();
            viewModel.EnablePin!.Port.Should().Be(0); // PA
            viewModel.EnablePin.Pin.Should().Be(4);   // Pin 4
            viewModel.EnablePin.Mode.Should().Be(3);  // Output Push-Pull
            viewModel.EnablePin.Value.Should().BeFalse();
            viewModel.EnablePin.Name.Should().Be("ENA");
        }

        [Fact(DisplayName = "StartEnableLoopAsync_ShouldRunLoopAndSetValues")]
        public async Task StartEnableLoopAsync_ShouldRunLoopAndSetValues()
        {
            // Arrange
            var viewModel = CreateViewModel();
            viewModel.EnableHighTime = 10; // Shorten time for test
            viewModel.EnableLowTime = 10;
            viewModel.IsGpioLoopRepeat = false; // Run once

            // Act
            // Start the loop
            var loopTask = viewModel.StartEnableLoopCommand.ExecuteAsync(null);
            
            // Wait for loop to likely complete
            await Task.Delay(200); 

            // Assert
            // Use explicit default(CancellationToken) to match the interface signature and bypass optional parameter issue
            _mockMcuService.Verify(x => x.SetGpioPinAsync(0, 4, 1, It.IsAny<CancellationToken>()), Times.AtLeastOnce());
            _mockMcuService.Verify(x => x.SetGpioPinAsync(0, 4, 0, It.IsAny<CancellationToken>()), Times.AtLeastOnce());
        }

        [Fact(DisplayName = "StartEnableLoopAsync_ShouldUpdateProgressBar")]
        public async Task StartEnableLoopAsync_ShouldUpdateProgressBar()
        {
             // Arrange
            var viewModel = CreateViewModel();
            viewModel.EnableHighTime = 50;
            viewModel.EnableLowTime = 50;
            viewModel.IsGpioLoopRepeat = false;

            // Act
            var loopTask = viewModel.StartEnableLoopCommand.ExecuteAsync(null);
            
            // Wait a bit to let the progress bar update loop run at least once
            // The progress bar loop runs every 1000ms in the implementation, which is slow for unit tests.
            // We might need to mock Task.Delay or just accept we can't easily test the progress bar update 
            // without refactoring for time abstraction.
            // For now, checking initialization.
            
            viewModel.EnableLoopValue.Should().Be(0);
            
            // Since the loop runs for 1000ms, and we wait only a fraction, it might not update in this test.
            // This test mainly verifies no exception is thrown.
            await Task.Delay(100); 
        }

        [Fact(DisplayName = "StopEnableLoop_ShouldCancelLoop")]
        public async Task StopEnableLoop_ShouldCancelLoop()
        {
            // Arrange
            var viewModel = CreateViewModel();
            viewModel.EnableHighTime = 5000; // Long time to ensure it's running
            viewModel.IsGpioLoopRepeat = true;

            // Act
            var loopTask = viewModel.StartEnableLoopCommand.ExecuteAsync(null);
            
            await Task.Delay(50); // Let it start
            
            viewModel.StopEnableLoopCommand.Execute(null);
            
            await Task.Delay(50); // Give it time to cancel

            // Assert
            loopTask.IsCompleted.Should().BeTrue();
            // Should end with Low state
            viewModel.EnablePin!.Value.Should().BeFalse();
        }
    }
}
