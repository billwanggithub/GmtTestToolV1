from playwright.sync_api import sync_playwright

def run():
    with sync_playwright() as p:
        # Connect to the running WebView2 instance via CDP
        # Ensure your app is running and the WebView is open on port 9222
        browser = p.chromium.connect_over_cdp("http://localhost:9222")
        
        # Get the first context and page
        # Usually the app window is the first available target
        context = browser.contexts[0]
        page = context.pages[0]
        
        print(f"Connected to page: {page.title()}")

        # --- Test Interactions ---

        # 1. Select 'CCO' profile from Config Mode dropdown
        # Note: 'select_option' works on <select> elements
        # Value '0' = COO, '1' = CCO, '2' = OOO, '3' = COP
        page.select_option('#configMode', value='1') 
        print("Selected Config Mode: CCO")

        # 2. Toggle the Cursor Checkbox
        try:
             # Force check the box
             page.check('#cursorCheck')
             print("Enabled Cursor")
        except Exception as e:
             print(f"Could not enable cursor: {e}")

        # 3. Change a numeric input value
        # #coo-yp2 is a <select> element, so we must use select_option instead of fill
        # The values in YP2 dropdown are typically strings like "100.000", "95.500", etc.
        # We should find an option value available in the list. For example "100.000" or try to select by index.
        # Let's try selecting the second option (index 1) which might be a valid value if available.
        # Or if we know a value, we can use it. Based on previous screenshots, "100.000" is an option.
        try:
             # Wait for the dropdown to be populated (options.length > 0)
             # Since we are in CCO mode, we must use the CCO ID: #cco-yp2
             page.wait_for_function("document.getElementById('cco-yp2').options.length > 0")
             
             # Select by index (safe) or by value if known
             page.select_option('#cco-yp2', index=1)
             val = page.input_value('#cco-yp2')
             print(f"Changed YP2 to index 1, value: {val}")
        except Exception as e:
             print(f"Could not select option for yp2: {e}")

        # 4. Verify Dropdown State (Open Loop)
        # Check if the dropdown exists and print its value
        open_loop_val = page.input_value('#openLoopSetting')
        print(f"Current Open Loop Value: {open_loop_val}")

        # 5. Take a Screenshot for verification
        page.screenshot(path="webview_test_result.png")
        print("Screenshot saved to webview_test_result.png")

        # Do NOT close the browser, as that might close your actual app window
        # browser.close() 

if __name__ == "__main__":
    run()
    