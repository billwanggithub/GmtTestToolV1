using FluentAssertions;
using GmtTestTool.Services.Data;
using GmtTestTool.Services;
using GmtTestTool.Models;
using Moq;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace GmtTestTool.Tests.UnitTests.Services
{
    public class ChipDefinitionLoaderTests : IDisposable
    {
        private readonly string _testChipsDir;
        private readonly Mock<ILogger> _mockLogger;

        public ChipDefinitionLoaderTests()
        {
            // Setup: Create a temporary 'chips' folder in the test execution directory
            _testChipsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips");
            if (!Directory.Exists(_testChipsDir))
            {
                Directory.CreateDirectory(_testChipsDir);
            }

            // Setup mock logger
            _mockLogger = new Mock<ILogger>();
        }

        public void Dispose()
        {
            // Teardown: Clean up the temporary folder
            if (Directory.Exists(_testChipsDir))
            {
                try 
                {
                    // Clean up only .json files we created to avoid deleting real things if config is wrong
                    foreach(var file in Directory.GetFiles(_testChipsDir, "TestChip*.json"))
                    {
                        File.Delete(file);
                    }
                }
                catch { /* Ignore cleanup errors */ }
            }
        }

        private void CreateTestChipFile(string filename, string chipName)
        {
            var data = new DeviceData
            {
                Devices = new List<DeviceInfo>
                {
                    new DeviceInfo 
                    { 
                        Name = chipName,
                        Chips = new List<ChipData>
                        {
                            new ChipData { Name = chipName + "_A" }
                        }
                    }
                }
            };
            
            var json = JsonConvert.SerializeObject(data);
            File.WriteAllText(Path.Combine(_testChipsDir, filename), json);
        }

        [Fact(DisplayName = "LoadDefinitions: Should load all valid JSON files when no filename specified")]
        public void LoadDefinitions_NoFilename_LoadsAll()
        {
            // Arrange
            CreateTestChipFile("TestChip1.json", "Device1");
            CreateTestChipFile("TestChip2.json", "Device2");
            var loader = new ChipDefinitionLoader(_mockLogger.Object);

            // Act
            var result = loader.LoadDefinitions();

            // Assert
            result.Should().NotBeNull();
            result.Should().Contain(d => d.Name == "Device1");
            result.Should().Contain(d => d.Name == "Device2");
        }

        [Fact(DisplayName = "LoadDefinitions: Should load specific file when filename provided")]
        public void LoadDefinitions_SpecificFilename_LoadsOnlyTarget()
        {
            // Arrange
            CreateTestChipFile("TestChipTarget.json", "TargetDevice");
            CreateTestChipFile("TestChipOther.json", "OtherDevice");
            var loader = new ChipDefinitionLoader(_mockLogger.Object);

            // Act
            var result = loader.LoadDefinitions("TestChipTarget.json");

            // Assert
            result.Should().HaveCount(1);
            result.Should().Contain(d => d.Name == "TargetDevice");
            result.Should().NotContain(d => d.Name == "OtherDevice");
        }

        [Fact(DisplayName = "LoadDefinitions: Should append .json extension if missing")]
        public void LoadDefinitions_MissingExtension_AppendsAndLoads()
        {
            // Arrange
            CreateTestChipFile("TestChipExt.json", "ExtDevice");
            var loader = new ChipDefinitionLoader(_mockLogger.Object);

            // Act
            var result = loader.LoadDefinitions("TestChipExt"); // No .json

            // Assert
            result.Should().HaveCount(1);
            result.Should().Contain(d => d.Name == "ExtDevice");
        }

        [Fact(DisplayName = "LoadDefinitions: Should return empty list for non-existent file")]
        public void LoadDefinitions_NonExistentFile_ReturnsEmpty()
        {
            // Arrange
            var loader = new ChipDefinitionLoader(_mockLogger.Object);

            // Act
            var result = loader.LoadDefinitions("NoSuchFile.json");

            // Assert
            result.Should().BeEmpty();
            
            // Verify warning was logged
            _mockLogger.Verify(
                l => l.Warning(It.Is<string>(msg => msg.Contains("不存在")), It.IsAny<bool>()), 
                Times.AtLeastOnce()
            );
        }



    }
}
