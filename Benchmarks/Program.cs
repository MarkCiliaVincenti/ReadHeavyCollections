// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Running;
Environment.SetEnvironmentVariable("R_HOME", "C:\\Program Files\\R\\R-4.2.1");
BenchmarkRunner.Run(typeof(Program).Assembly);
