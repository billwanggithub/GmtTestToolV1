using FluentAssertions;
using GmtTestTool.Services;
using GmtTestTool.Services.Hardware;
using GmtTestTool.Services.Hardware.Pwm;
using Moq;
using Xunit;

namespace GmtTestTool.Tests.UnitTests.Services
{
    public class HardwareControlServiceTests
    {
        private readonly Mock<ILogger> _mockLogger;
        private readonly Mock<ITransportLayer> _mockTransport;
        private readonly UsbDeviceManager _usbDeviceManager;

        public HardwareControlServiceTests()
        {
            _mockLogger = new Mock<ILogger>();
            _mockTransport = new Mock<ITransportLayer>();
            // UsbDeviceManager is a concrete dependency, so we instantiate it with a mock logger.
            _usbDeviceManager = new UsbDeviceManager(_mockLogger.Object);
        }

        [Fact(DisplayName = "Init: Should initialize default PWMs correctly")]
        public void Constructor_ShouldInitializePwms()
        {
            // Arrange & Act
            var service = new HardwareControlService(_mockTransport.Object, _usbDeviceManager, _mockLogger.Object);

            // Assert
            service.Pwms.Should().NotBeNull();
            service.Pwms.Should().Contain(p => p.Name == "MCU Timer 0");
            service.Pwms.Should().Contain(p => p.Name == "MCU Timer 1");
            service.Pwms.Should().Contain(p => p.Name == "Mxxxx Chip PWM");
        }

        [Fact(DisplayName = "CreateProtocolService: Should return MockHardwareService when useMock is true")]
        public void CreateProtocolService_WithMock_ReturnsMockService()
        {
            // Arrange
            var service = new HardwareControlService(_mockTransport.Object, _usbDeviceManager, _mockLogger.Object);

            // Act
            var protocol = service.CreateProtocolService(ProtocolType.I2C, useMock: true);

            // Assert
            protocol.Should().NotBeNull();
            protocol.Should().BeOfType<MockHardwareService>();
        }

        [Fact(DisplayName = "CreateProtocolService: Should return correct Real Service type for UART")]
        public void CreateProtocolService_RealUART_ReturnsUartOverHidService()
        {
            // Arrange
            var service = new HardwareControlService(_mockTransport.Object, _usbDeviceManager, _mockLogger.Object);

            // Act
            var protocol = service.CreateProtocolService(ProtocolType.UART, useMock: false);

            // Assert
            protocol.Should().NotBeNull();
            protocol.Should().BeOfType<UartOverHidService>();
        }

        [Fact(DisplayName = "CreateProtocolService: Should return correct Real Service type for I2C")]
        public void CreateProtocolService_RealI2C_ReturnsI2cOverHidService()
        {
            // Arrange
            var service = new HardwareControlService(_mockTransport.Object, _usbDeviceManager, _mockLogger.Object);

            // Act
            var protocol = service.CreateProtocolService(ProtocolType.I2C, useMock: false, deviceAddress: "0x50");

            // Assert
            protocol.Should().NotBeNull();
            protocol.Should().BeOfType<I2cOverHidService>();
            
            // Verify address property if accessible, or just type check for now
            var i2cService = protocol as I2cOverHidService;
            i2cService.Should().NotBeNull();
            i2cService!.DeviceAddress.Should().Be(0x50);
        }

        [Fact(DisplayName = "CreateProtocolService: Should return correct Real Service type for USB_HID")]
        public void CreateProtocolService_RealUSB_ReturnsUsbHidService()
        {
             // Arrange
            var service = new HardwareControlService(_mockTransport.Object, _usbDeviceManager, _mockLogger.Object);

            // Act
            var protocol = service.CreateProtocolService(ProtocolType.USB_HID, useMock: false);

            // Assert
            protocol.Should().NotBeNull();
            protocol.Should().BeOfType<UsbHidService>();
        }
    }
}
