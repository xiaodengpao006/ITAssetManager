Dim osArch, x
osArch = ""
If osArch = "" Then
    For Each x In Array(1, 2)
        If x = 1 Then
            osArch = "64"
        Else
            osArch = "32"
        End If
        Exit For
    Next
End If
WScript.Echo osArch
