import os

# 1. Update MainViewModel.cs
vm_path = r'ITAssetManager.Wpf/ViewModels/MainViewModel.cs'
with open(vm_path, 'r', encoding='utf-8') as f:
    vm_text = f.read()

# Normalize
vm_text = vm_text.replace('\r\n', '\n')

# Add properties
prop_target = "public bool IsLedgerActive => CurrentModuleTag == \"ledger\";"
prop_replacement = """public bool IsLedgerActive => CurrentModuleTag == "ledger";

        private readonly Stack<string> _navigationBackStack = new();
        private readonly Stack<string> _navigationForwardStack = new();
        private bool _isNavigatingHistory = false;

        [ObservableProperty]
        private bool _canGoBack;

        [ObservableProperty]
        private bool _canGoForward;"""

if prop_target in vm_text:
    vm_text = vm_text.replace(prop_target, prop_replacement)
    print("Added navigation properties to MainViewModel")
else:
    print("ERROR: prop_target not found in MainViewModel")

# Add OnIsDrawerOpenChanged
drawer_target = "private bool isDrawerOpen;"
drawer_replacement = """private bool isDrawerOpen;

        partial void OnIsDrawerOpenChanged(bool value)
        {
            UpdateCanNavigateState();
        }"""

if drawer_target in vm_text:
    vm_text = vm_text.replace(drawer_target, drawer_replacement)
    print("Added OnIsDrawerOpenChanged to MainViewModel")
else:
    print("ERROR: drawer_target not found in MainViewModel")

# Update SwitchToWorkbench
switch_target = """        public void SwitchToWorkbench(string tag)
        {
            CurrentModuleTag = tag;"""

switch_replacement = """        public void SwitchToWorkbench(string tag)
        {
            if (!_isNavigatingHistory)
            {
                if (!string.IsNullOrEmpty(CurrentModuleTag) && CurrentModuleTag != tag)
                {
                    _navigationBackStack.Push(CurrentModuleTag);
                    _navigationForwardStack.Clear();
                }
            }

            CurrentModuleTag = tag;"""

if switch_target in vm_text:
    vm_text = vm_text.replace(switch_target, switch_replacement)
    print("Updated SwitchToWorkbench start in MainViewModel")
else:
    print("ERROR: switch_target not found in MainViewModel")

# Add UpdateCanNavigateState, GoBack, GoForward at end of SwitchToWorkbench
end_switch_target = """            finally
            {
                SetLoading(false);
            }
        }"""

end_switch_replacement = """            finally
            {
                SetLoading(false);
            }
            UpdateCanNavigateState();
        }

        public void UpdateCanNavigateState()
        {
            CanGoBack = IsDrawerOpen || _navigationBackStack.Count > 0 || (CurrentModuleTag != "ledger" && !string.IsNullOrEmpty(CurrentModuleTag));
            CanGoForward = _navigationForwardStack.Count > 0;
        }

        [RelayCommand]
        public void GoBack()
        {
            if (IsDrawerOpen)
            {
                IsDrawerOpen = false;
                return;
            }

            if (_navigationBackStack.Count > 0)
            {
                string prevTag = _navigationBackStack.Pop();
                if (!string.IsNullOrEmpty(CurrentModuleTag))
                {
                    _navigationForwardStack.Push(CurrentModuleTag);
                }
                _isNavigatingHistory = true;
                try
                {
                    SwitchToWorkbench(prevTag);
                }
                finally
                {
                    _isNavigatingHistory = false;
                }
            }
            else if (CurrentModuleTag != "ledger" && !string.IsNullOrEmpty(CurrentModuleTag))
            {
                _navigationForwardStack.Push(CurrentModuleTag);
                _isNavigatingHistory = true;
                try
                {
                    SwitchToWorkbench("ledger");
                }
                finally
                {
                    _isNavigatingHistory = false;
                }
            }
            UpdateCanNavigateState();
        }

        [RelayCommand]
        public void GoForward()
        {
            if (_navigationForwardStack.Count > 0)
            {
                string nextTag = _navigationForwardStack.Pop();
                if (!string.IsNullOrEmpty(CurrentModuleTag))
                {
                    _navigationBackStack.Push(CurrentModuleTag);
                }
                _isNavigatingHistory = true;
                try
                {
                    SwitchToWorkbench(nextTag);
                }
                finally
                {
                    _isNavigatingHistory = false;
                }
            }
            UpdateCanNavigateState();
        }"""

if end_switch_target in vm_text:
    vm_text = vm_text.replace(end_switch_target, end_switch_replacement)
    print("Added GoBack/GoForward methods to MainViewModel")
else:
    print("ERROR: end_switch_target not found in MainViewModel")

with open(vm_path, 'w', encoding='utf-8', newline='\r\n') as f:
    f.write(vm_text.replace('\n', '\r\n'))

print("MainViewModel.cs updated successfully!")
