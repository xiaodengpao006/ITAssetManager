//go:build !windows

package main

import (
	"context"
	"errors"

	"itassetmanager-web/internal/config"
)

func isWindowsService() bool { return false }

func runAsWindowsService(_ string, _ func(ctx context.Context) error) error {
	return errors.New("windows service mode is only supported on Windows")
}

func handleServiceControlCommand(_ string, _ *config.Config, _ string) (bool, error) {
	return false, nil
}
