using CommunityToolkit.Mvvm.Messaging;
using FluentAssertions;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;
using Moq;
using Xunit;

namespace GmtTestTool.Tests.UnitTests.ViewModels
{
    public class RegisterTestViewModelTests
    {
        private readonly Mock<ILogger> _mockLogger;
        private readonly Mock<IMessenger> _mockMessenger;

        public RegisterTestViewModelTests()
        {
            _mockLogger = new Mock<ILogger>();
            _mockMessenger = new Mock<IMessenger>();
        }

        [Fact(DisplayName = "Constructor: Should initialize with empty items")]
        public void Constructor_ShouldInitializeEmpty()
        {
            // Arrange & Act
            var vm = new RegisterTestViewModel(_mockLogger.Object, _mockMessenger.Object);

            // Assert
            vm.TestItems.Should().NotBeNull();
            vm.TestItems.Should().BeEmpty();
        }

        [Fact(DisplayName = "AddTestItem: Should add item and set default properties")]
        public void AddTestItem_ShouldAddItemAndSetDefaults()
        {
            // Arrange
            var vm = new RegisterTestViewModel(_mockLogger.Object, _mockMessenger.Object);
            var item = new RegisterItemViewModel { DisplayName = "Test Item" };

            // Act
            vm.AddTestItem(item);

            // Assert
            vm.TestItems.Should().Contain(item);
            vm.TestItems.Count.Should().Be(1);
            vm.SelectedItem.Should().Be(item);
            
            // Verify default positioning logic (X/Y should be set if 0)
            item.X.Should().BeGreaterThan(0);
            item.Y.Should().BeGreaterThan(0);
            
            // Verify default sizing logic
            item.Width.Should().BeGreaterThan(0);
            item.Height.Should().BeGreaterThan(0);
        }

        [Fact(DisplayName = "AddTestItem: Should not add duplicate item")]
        public void AddTestItem_Duplicate_ShouldNotAdd()
        {
            // Arrange
            var vm = new RegisterTestViewModel(_mockLogger.Object, _mockMessenger.Object);
            var item = new RegisterItemViewModel { DisplayName = "Test Item" };
            vm.AddTestItem(item);

            // Act
            vm.AddTestItem(item);

            // Assert
            vm.TestItems.Count.Should().Be(1);
        }

        [Fact(DisplayName = "RemoveItem: Should remove specified item")]
        public void RemoveItem_ShouldRemoveItem()
        {
            // Arrange
            var vm = new RegisterTestViewModel(_mockLogger.Object, _mockMessenger.Object);
            var item = new RegisterItemViewModel { DisplayName = "Test Item" };
            vm.AddTestItem(item);
            vm.TestItems.Should().Contain(item); // Pre-check

            // Act
            // Execute the RemoveItemCommand
            if(vm.RemoveItemCommand.CanExecute(item))
            {
                vm.RemoveItemCommand.Execute(item);
            }

            // Assert
            vm.TestItems.Should().NotContain(item);
            vm.TestItems.Should().BeEmpty();
        }
    }
}
