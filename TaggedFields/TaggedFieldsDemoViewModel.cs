using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmtTestTool.Models;
using GmtTestTool.Services;
using GmtTestTool.ViewModels;

namespace GmtTestTool.TaggedFields;

public partial class TaggedFieldsDemoViewModel : ObservableObject
{
    private readonly ILogger _logger;
    private readonly RegisterViewViewModel _registerViewViewModel;
    private readonly JsonParser _jsonParser;

    [ObservableProperty]
    private TaggedFieldsViewModel _taggedFieldsVM;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    public TaggedFieldsDemoViewModel(
        ILogger logger,
        RegisterViewViewModel registerViewViewModel,
        JsonParser jsonParser,
        TaggedFieldsViewModel taggedFieldsVM)
    {
        _logger = logger;
        _registerViewViewModel = registerViewViewModel;
        _jsonParser = jsonParser;
        _taggedFieldsVM = taggedFieldsVM;
    }

    [RelayCommand]
    public async Task InitializeAsync()
    {
        // Check if data is loaded, if not, load MXXXX.json
        if (_registerViewViewModel.RegisterTree.Count == 0)
        {
            string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chips", "MXXXX.json");
            if (!File.Exists(defaultPath))
            {
                // Fallback to root for backward compatibility
                defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MXXXX.json");
            }

            if (File.Exists(defaultPath))
            {
                StatusMessage = "Loading MXXXX.json...";
                
                try 
                {
                    // Load the file into the main view model
                    await _registerViewViewModel.LoadFile(defaultPath);
                    StatusMessage = "MXXXX.json loaded. Randomizing fields...";
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Error loading file: {ex.Message}";
                    _logger.Error($"Demo load failed: {ex.Message}");
                    return;
                }
            }
            else
            {
                 StatusMessage = "MXXXX.json not found in execution directory.";
                 _logger.Warning("MXXXX.json not found for demo.");
                 return;
            }
        }
        
        RandomizeFields();
    }

    [RelayCommand]
    public void RandomizeFields()
    {
        // 1. Collect all tags from the current tree
        var allTags = new List<string>();
        
        // We need the RegisterTree from RegisterViewViewModel
        // If it's empty, we might need to trigger the load (handled in InitializeAsync).
        
        // Let's assume RegisterViewViewModel has the tree.
        if (_registerViewViewModel.RegisterTree.Count == 0)
        {
            StatusMessage = "Please load a register file first in the main window.";
            return;
        }

        foreach (var peripheral in _registerViewViewModel.RegisterTree)
        {
            if (peripheral.Peripheral == null) continue;
            foreach (var register in peripheral.Children)
            {
                 if (register.Register == null) continue;
                 foreach (var field in register.Register.Fields)
                 {
                     if (!string.IsNullOrEmpty(field.Tag))
                     {
                         allTags.Add(field.Tag);
                     }
                 }
            }
        }

        if (allTags.Count == 0)
        {
             StatusMessage = "No tags found in the loaded registers.";
             return;
        }

        // 2. Pick N random tags
        var random = new Random();
        int count = Math.Min(5, allTags.Count); // Pick 5 or fewer
        var distinctTags = allTags.Distinct().OrderBy(x => random.Next()).Take(count).ToList();

        // 3. Update the TaggedFieldsViewModel
        TaggedFieldsVM.LoadFields(_registerViewViewModel.RegisterTree, distinctTags);
        
        StatusMessage = $"Loaded {distinctTags.Count} random fields.";
    }
}
